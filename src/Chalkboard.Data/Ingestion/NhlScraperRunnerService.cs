using System.Collections.Concurrent;
using System.Diagnostics;
using Chalkboard.Core.Common;
using Chalkboard.Core.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Chalkboard.Data.Ingestion;

public sealed class NhlScraperRunnerService(
    NhlDataIngestionService ingestionService,
    IngestionOptions options,
    ILogger<NhlScraperRunnerService> logger)
{
    private static readonly SemaphoreSlim RunLock = new(1, 1);

    public async Task<Result<ScrapeAndIngestSummary>> RunScraperAndIngestAsync(
        bool forceIngest = true,
        int maxGames = 10,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default)
    {
        if (!await RunLock.WaitAsync(0, cancellationToken))
        {
            return Result.Failure<ScrapeAndIngestSummary>(
                Error.Conflict("NhlScraper.AlreadyRunning", "An NHL scraper run is already in progress. Please wait for it to finish."));
        }

        try
        {
            var repoRoot = DatabasePathResolver.FindRepositoryRoot();
            if (string.IsNullOrWhiteSpace(repoRoot))
            {
                return Result.Failure<ScrapeAndIngestSummary>(
                    Error.NotFound("NhlScraper.RepoNotFound", "Could not locate repository root containing scraper/run-nhl."));
            }

            var scriptPath = Path.Combine(repoRoot, "scraper", "run-nhl");
            if (!File.Exists(scriptPath))
            {
                return Result.Failure<ScrapeAndIngestSummary>(
                    Error.NotFound("NhlScraper.ScriptNotFound", $"NHL scraper entrypoint not found at '{scriptPath}'."));
            }

            var dataRoot = Path.GetFullPath(options.NhlScraperDataDir);
            var (season, targetDir) = ResolveActiveSeasonAndDir(dataRoot);

            logger.LogInformation(
                "Starting NHL scraper via {Script} for season {Season} -> {OutputDir}",
                scriptPath, season, targetDir);

            var sw = Stopwatch.StartNew();
            var logLines = new ConcurrentQueue<string>();

            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "bash",
                    WorkingDirectory = Path.Combine(repoRoot, "scraper"),
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.StartInfo.ArgumentList.Add(scriptPath);
            process.StartInfo.ArgumentList.Add("--season");
            process.StartInfo.ArgumentList.Add(season);
            process.StartInfo.ArgumentList.Add("--output-dir");
            process.StartInfo.ArgumentList.Add(targetDir);
            process.StartInfo.ArgumentList.Add("--max-games");
            process.StartInfo.ArgumentList.Add(maxGames.ToString());

            void HandleLine(string? line)
            {
                if (string.IsNullOrWhiteSpace(line)) return;
                logLines.Enqueue(line);
                while (logLines.Count > 40) logLines.TryDequeue(out _);
                onOutputLine?.Invoke(line);
            }

            process.OutputDataReceived += (_, e) => HandleLine(e.Data);
            process.ErrorDataReceived += (_, e) => HandleLine(e.Data);

            if (!process.Start())
            {
                return Result.Failure<ScrapeAndIngestSummary>(
                    Error.Failure("NhlScraper.StartFailed", "Failed to start the NHL scraper process."));
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync(cancellationToken);
            sw.Stop();

            var tail = logLines.ToList();
            if (process.ExitCode != 0)
            {
                var lastLine = tail.LastOrDefault() ?? "Unknown error";
                return Result.Failure<ScrapeAndIngestSummary>(
                    Error.Failure("NhlScraper.NonZeroExit", $"NHL scraper exited with code {process.ExitCode}: {lastLine}"));
            }

            onOutputLine?.Invoke("NHL scrape finished. Starting SQLite re-ingestion...");

            var ingestRes = await ingestionService.IngestAsync(
                dataDirectoryOverride: targetDir,
                force: forceIngest,
                cancellationToken: cancellationToken);

            if (!ingestRes.TryGetValue(out var ingestSummary))
            {
                return Result.Failure<ScrapeAndIngestSummary>(
                    ingestRes.TryGetError(out var err)
                        ? err
                        : Error.Failure("NhlScraper.IngestFailed", "NHL scrape succeeded, but SQLite ingestion failed."));
            }

            return Result.Success(new ScrapeAndIngestSummary(
                Season: season,
                OutputDirectory: targetDir,
                ScrapeDuration: sw.Elapsed,
                Ingestion: ingestSummary,
                LogTail: tail));
        }
        finally
        {
            RunLock.Release();
        }
    }

    private static (string Season, string OutputDir) ResolveActiveSeasonAndDir(string dataRoot)
    {
        if (Directory.Exists(dataRoot))
        {
            var latestSeasonDir = Directory.GetDirectories(dataRoot)
                .Select(d => (Path: d, Name: Path.GetFileName(d)))
                .Where(x => x.Name.Length == 7 && x.Name[4] == '-')
                .OrderByDescending(x => x.Name, StringComparer.Ordinal)
                .FirstOrDefault();

            if (!string.IsNullOrEmpty(latestSeasonDir.Path))
                return (latestSeasonDir.Name, latestSeasonDir.Path);
        }

        var now = DateTime.UtcNow;
        var startYear = now.Month >= 10 ? now.Year : now.Year - 1;
        var season = $"{startYear}-{(startYear + 1) % 100:00}";
        return (season, Path.Combine(dataRoot, season));
    }
}
