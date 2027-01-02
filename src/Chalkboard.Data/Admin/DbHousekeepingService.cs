using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;
using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Data.Ingestion;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalkboard.Data.Admin;

public sealed class DbHousekeepingService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    IngestionOptions options)
{
    private const int JobRetentionDays = 30;
    private const int ScraperRunRetentionDays = 60;
    private const int MaxBackupsToKeep = 7;

    public async Task<Result<string>> RunHousekeepingAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var jobCutoff = DateTime.UtcNow.AddDays(-JobRetentionDays);
        var prunedJobs = await db.BackgroundJobs
            .Where(j =>
                (j.Status == BackgroundJobStatuses.Succeeded
                 || j.Status == BackgroundJobStatuses.Failed
                 || j.Status == BackgroundJobStatuses.Cancelled)
                && (j.FinishedUtc ?? j.RequestedUtc) < jobCutoff)
            .ExecuteDeleteAsync(cancellationToken);

        var runCutoff = DateTime.UtcNow.AddDays(-ScraperRunRetentionDays);
        var prunedRuns = await db.ScraperRuns
            .Where(r => r.Status != "Running" && (r.FinishedUtc ?? r.StartedUtc) < runCutoff)
            .ExecuteDeleteAsync(cancellationToken);

        var dbSizeMb = await GetDatabaseSizeMbAsync(db, cancellationToken);
        var proxyNote = await CheckProxyReachabilityAsync(cancellationToken);
        var backupNote = await TryCreateCompressedBackupAsync(db.Database.GetConnectionString(), cancellationToken);

        var parts = new List<string>
        {
            $"Pruned {prunedJobs} jobs / {prunedRuns} runs",
            $"DB {dbSizeMb:0.0} MB"
        };

        if (!string.IsNullOrWhiteSpace(proxyNote))
            parts.Add(proxyNote);
        if (!string.IsNullOrWhiteSpace(backupNote))
            parts.Add(backupNote);

        return Result.Success(string.Join(" · ", parts));
    }

    private static async Task<double> GetDatabaseSizeMbAsync(ChalkboardDbContext db, CancellationToken ct)
    {
        try
        {
            await db.Database.OpenConnectionAsync(ct);
            try
            {
                var conn = (NpgsqlConnection)db.Database.GetDbConnection();
                await using var cmd = new NpgsqlCommand("SELECT pg_database_size(current_database());", conn);
                var scalar = await cmd.ExecuteScalarAsync(ct);
                if (scalar is long bytes)
                    return bytes / (1024.0 * 1024.0);
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
        }
        catch
        {
            // Non-fatal telemetry read.
        }
        return 0;
    }

    private async Task<string?> CheckProxyReachabilityAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.NbaProxyUrl))
            return null;

        if (!Uri.TryCreate(options.NbaProxyUrl, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
            return "Proxy URL invalid";

        var port = uri.Port > 0 ? uri.Port : 1080;
        try
        {
            using var tcp = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));
            await tcp.ConnectAsync(uri.Host, port, timeoutCts.Token);
            return "Proxy OK";
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return "Proxy unreachable";
        }
    }

    private async Task<string> TryCreateCompressedBackupAsync(string? connectionString, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return "Backup skipped (no connection string)";

        var csb = new NpgsqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(csb.Host) || string.IsNullOrWhiteSpace(csb.Database))
            return "Backup skipped (incomplete connection)";

        var backupDir = ResolveBackupDirectory();
        Directory.CreateDirectory(backupDir);

        var fileName = $"chalkboard-{DateTime.UtcNow:yyyyMMdd-HHmmss}.dump";
        var targetPath = Path.Combine(backupDir, fileName);

        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "pg_dump",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        proc.StartInfo.ArgumentList.Add("--format=custom");
        proc.StartInfo.ArgumentList.Add("--compress=6");
        proc.StartInfo.ArgumentList.Add("--no-password");
        proc.StartInfo.ArgumentList.Add("--host");
        proc.StartInfo.ArgumentList.Add(csb.Host);
        proc.StartInfo.ArgumentList.Add("--port");
        proc.StartInfo.ArgumentList.Add((csb.Port > 0 ? csb.Port : 5432).ToString());
        if (!string.IsNullOrWhiteSpace(csb.Username))
        {
            proc.StartInfo.ArgumentList.Add("--username");
            proc.StartInfo.ArgumentList.Add(csb.Username);
        }
        proc.StartInfo.ArgumentList.Add("--dbname");
        proc.StartInfo.ArgumentList.Add(csb.Database);
        proc.StartInfo.ArgumentList.Add("--file");
        proc.StartInfo.ArgumentList.Add(targetPath);

        if (!string.IsNullOrWhiteSpace(csb.Password))
            proc.StartInfo.Environment["PGPASSWORD"] = csb.Password;

        try
        {
            if (!proc.Start())
                return "Backup skipped (pg_dump failed to start)";

            var stderrTask = proc.StandardError.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);
            var stderr = await stderrTask;

            if (proc.ExitCode != 0)
            {
                TryDeleteFile(targetPath);
                var firstLine = stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? $"exit {proc.ExitCode}";
                return $"Backup failed ({firstLine.Trim()})";
            }
        }
        catch (Win32Exception)
        {
            TryDeleteFile(targetPath);
            return "Backup skipped (pg_dump unavailable)";
        }
        catch (OperationCanceledException)
        {
            try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
            TryDeleteFile(targetPath);
            throw;
        }

        var sizeMb = new FileInfo(targetPath).Length / (1024.0 * 1024.0);
        PruneOldBackups(backupDir);
        return $"Backup {sizeMb:0.0} MB";
    }

    private string ResolveBackupDirectory()
    {
        if (!string.IsNullOrWhiteSpace(options.BackupDir))
            return Path.GetFullPath(options.BackupDir);
        if (Directory.Exists("/data"))
            return "/data/backups";
        return Path.Combine(Path.GetTempPath(), "chalkboard-backups");
    }

    private static void PruneOldBackups(string backupDir)
    {
        try
        {
            var oldFiles = new DirectoryInfo(backupDir)
                .GetFiles("chalkboard-*.dump")
                .OrderByDescending(f => f.CreationTimeUtc)
                .Skip(MaxBackupsToKeep);

            foreach (var f in oldFiles)
                TryDeleteFile(f.FullName);
        }
        catch
        {
            // Best-effort backup rotation.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Ignore cleanup errors.
        }
    }
}
