using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Chalkboard.Core.Common;
using Chalkboard.Core.Infrastructure;
using Chalkboard.Data.Admin;
using Microsoft.Extensions.Logging;

namespace Chalkboard.Data.Ingestion;

public sealed record ScrapeAndIngestSummary(
    string Season,
    string OutputDirectory,
    TimeSpan ScrapeDuration,
    IngestionSummary Ingestion,
    IReadOnlyList<string> LogTail);

public sealed class NbaScraperRunnerService(
    NbaDataIngestionService ingestionService,
    ScraperObservabilityService observability,
    IngestionOptions options,
    ILogger<NbaScraperRunnerService> logger)
{
    private static readonly SemaphoreSlim RunLock = new(1, 1);

    public async Task<Result<ScrapeAndIngestSummary>> RunScraperAndIngestAsync(
        bool forceIngest = true,
        int maxGames = 10,
        Action<string>? onOutputLine = null,
        IReadOnlyList<string>? jobs = null,
        double? delaySeconds = null,
        string? proxyUrl = null,
        string triggerType = "Manual",
        CancellationToken cancellationToken = default)
    {
        if (!await RunLock.WaitAsync(0, cancellationToken))
        {
            return Result.Failure<ScrapeAndIngestSummary>(
                Error.Conflict("Scraper.AlreadyRunning", "A scraper run is already in progress. Please wait for it to finish."));
        }

        long? runId = null;
        var sw = Stopwatch.StartNew();
        var logLines = new ConcurrentQueue<string>();

        try
        {
            var scraperDir = ResolveScraperDirectory(options.ScraperDir);
            if (string.IsNullOrWhiteSpace(scraperDir))
            {
                return Result.Failure<ScrapeAndIngestSummary>(
                    Error.NotFound("Scraper.RepoNotFound", "Could not locate scraper directory containing scraper/run."));
            }

            var scriptPath = Path.Combine(scraperDir, "run");
            if (!File.Exists(scriptPath))
            {
                return Result.Failure<ScrapeAndIngestSummary>(
                    Error.NotFound("Scraper.ScriptNotFound", $"Scraper entrypoint not found at '{scriptPath}'."));
            }

            var dataRoot = Path.GetFullPath(options.ScraperDataDir);
            var (season, targetDir) = ResolveActiveSeasonAndDir(dataRoot);
            var effectiveProxy = !string.IsNullOrWhiteSpace(proxyUrl) ? proxyUrl.Trim() : options.NbaProxyUrl;
            const bool usesProxy = false;

            runId = await observability.StartRunAsync("NBA", triggerType, jobs, usesProxy, cancellationToken);

            logger.LogInformation(
                "Starting NBA scraper via {Script} for season {Season} jobs={Jobs} proxy={Proxy} -> {OutputDir}",
                scriptPath,
                season,
                jobs is { Count: > 0 } ? string.Join(",", jobs) : "all",
                !string.IsNullOrWhiteSpace(effectiveProxy) ? "direct-with-fallback" : "direct",
                targetDir);

            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "bash",
                    WorkingDirectory = scraperDir,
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
            process.StartInfo.ArgumentList.Add(maxGames.ToString(CultureInfo.InvariantCulture));

            if (jobs is { Count: > 0 })
            {
                process.StartInfo.ArgumentList.Add("--jobs");
                foreach (var job in jobs)
                    process.StartInfo.ArgumentList.Add(job);
            }

            if (delaySeconds.HasValue)
            {
                process.StartInfo.ArgumentList.Add("--delay");
                process.StartInfo.ArgumentList.Add(delaySeconds.Value.ToString("0.##", CultureInfo.InvariantCulture));
            }

            if (!string.IsNullOrWhiteSpace(effectiveProxy))
            {
                process.StartInfo.ArgumentList.Add("--proxy");
                process.StartInfo.ArgumentList.Add(effectiveProxy);
            }

            var proxyFallbackUsed = false;

            void HandleLine(string? line)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    return;
                }

                if (!proxyFallbackUsed
                    && (line.Contains("falling back to configured proxy", StringComparison.OrdinalIgnoreCase)
                        || line.Contains("retrying via configured proxy", StringComparison.OrdinalIgnoreCase)
                        || line.Contains("retrying via proxy", StringComparison.OrdinalIgnoreCase)))
                {
                    proxyFallbackUsed = true;
                }

                logLines.Enqueue(line);
                while (logLines.Count > 40)
                {
                    logLines.TryDequeue(out _);
                }

                onOutputLine?.Invoke(line);
            }

            process.OutputDataReceived += (_, e) => HandleLine(e.Data);
            process.ErrorDataReceived += (_, e) => HandleLine(e.Data);

            if (!process.Start())
            {
                return Result.Failure<ScrapeAndIngestSummary>(
                    Error.Failure("Scraper.StartFailed", "Failed to start the scraper process."));
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            await process.WaitForExitAsync(cancellationToken);
            sw.Stop();

            var tail = logLines.ToList();
            if (process.ExitCode != 0)
            {
                var classified = ScraperFailureClassifier.Deduce("NBA", process.ExitCode, tail);
                var persistedTail = classified.IsClassified ? null : tail.TakeLast(10).ToList();
                logger.LogWarning("NBA scraper failed: {Reason}", classified.Reason);
                if (runId.HasValue)
                    await observability.CompleteRunAsync(runId.Value, "NBA", false, 0, 0, sw.Elapsed.TotalSeconds, classified.Reason, persistedTail, cancellationToken, usedProxy: proxyFallbackUsed);
                return Result.Failure<ScrapeAndIngestSummary>(
                    Error.Failure("Scraper.NonZeroExit", classified.Reason));
            }

            onOutputLine?.Invoke("Scrape finished. Starting PostgreSQL ingestion...");

            var ingestRes = await ingestionService.IngestAsync(
                dataDirectoryOverride: targetDir,
                force: forceIngest,
                cancellationToken: cancellationToken);

            if (!ingestRes.TryGetValue(out var ingestSummary))
            {
                var err = ingestRes.TryGetError(out var e)
                    ? e
                    : Error.Failure("Scraper.IngestFailed", "Scrape succeeded, but PostgreSQL ingestion failed.");
                var reason = $"[Ingestion Failed] {err.Description}";
                if (runId.HasValue)
                    await observability.CompleteRunAsync(runId.Value, "NBA", false, 0, 0, sw.Elapsed.TotalSeconds, reason, null, cancellationToken, usedProxy: proxyFallbackUsed);
                return Result.Failure<ScrapeAndIngestSummary>(err);
            }

            if (runId.HasValue)
            {
                await observability.CompleteRunAsync(
                    runId.Value, "NBA", true,
                    ingestSummary.FilesIngested, ingestSummary.RecordsUpserted,
                    sw.Elapsed.TotalSeconds, null, null, cancellationToken, usedProxy: proxyFallbackUsed);
            }

            return Result.Success(new ScrapeAndIngestSummary(
                Season: season,
                OutputDirectory: targetDir,
                ScrapeDuration: sw.Elapsed,
                Ingestion: ingestSummary,
                LogTail: tail));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (runId.HasValue)
                await observability.CompleteRunAsync(runId.Value, "NBA", false, 0, 0, sw.Elapsed.TotalSeconds, ex.Message, logLines.ToList(), CancellationToken.None);
            throw;
        }
        finally
        {
            RunLock.Release();
        }
    }

    private static string? ResolveScraperDirectory(string? configuredDir)
    {
        if (!string.IsNullOrWhiteSpace(configuredDir) && Directory.Exists(configuredDir))
            return Path.GetFullPath(configuredDir);
        var repoRoot = DatabasePathResolver.FindRepositoryRoot();
        return string.IsNullOrWhiteSpace(repoRoot) ? null : Path.Combine(repoRoot, "scraper");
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
            {
                return (latestSeasonDir.Name, latestSeasonDir.Path);
            }
        }

        // Default to current NBA season directory
        var now = DateTime.UtcNow;
        var startYear = now.Month >= 10 ? now.Year : now.Year - 1;
        var season = $"{startYear}-{(startYear + 1) % 100:00}";
        return (season, Path.Combine(dataRoot, season));
    }
}
