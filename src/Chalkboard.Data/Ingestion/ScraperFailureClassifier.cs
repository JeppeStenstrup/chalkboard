namespace Chalkboard.Data.Ingestion;

public sealed record ClassifiedScraperFailure(string Reason, bool IsClassified);

/// <summary>
/// Deduces a concise, human-readable failure reason from scraper exit codes and output lines
/// without requiring full logs to be persisted in PostgreSQL on every run.
/// </summary>
public static class ScraperFailureClassifier
{
    private const string MarkerPrefix = "CHALKBOARD_FAILURE_REASON:";

    public static ClassifiedScraperFailure Deduce(
        string sportLabel,
        int exitCode,
        IReadOnlyList<string> logLines)
    {
        for (var i = logLines.Count - 1; i >= 0; i--)
        {
            var line = logLines[i]?.Trim();
            if (string.IsNullOrEmpty(line))
                continue;

            var markerIdx = line.IndexOf(MarkerPrefix, StringComparison.OrdinalIgnoreCase);
            if (markerIdx < 0)
                continue;

            var payload = line[(markerIdx + MarkerPrefix.Length)..].Trim();
            var pipeIdx = payload.IndexOf('|');
            if (pipeIdx > 0)
            {
                var code = payload[..pipeIdx].Trim().ToUpperInvariant();
                var detail = payload[(pipeIdx + 1)..].Trim();
                var label = FormatCodeLabel(code);
                return new ClassifiedScraperFailure($"[{label}] {detail}", IsClassified: true);
            }

            if (!string.IsNullOrWhiteSpace(payload))
                return new ClassifiedScraperFailure($"[Scraper Error] {payload}", IsClassified: true);
        }

        var joined = string.Join("\n", logLines);
        var lastLine = FindLastMeaningfulLine(logLines) ?? "Unknown error";

        if (ContainsAny(joined, "ProxyError", "SOCKS", "socks5", "Cannot connect to proxy"))
            return new ClassifiedScraperFailure($"[Pi Proxy Unreachable] {lastLine}", IsClassified: true);

        if (ContainsAny(joined, "403 Client Error", "HTTP 403", "403 Forbidden"))
            return new ClassifiedScraperFailure($"[Upstream Blocked (HTTP 403)] {lastLine}", IsClassified: true);

        if (ContainsAny(joined, "429 Client Error", "HTTP 429", "Too Many Requests"))
            return new ClassifiedScraperFailure($"[Rate Limited (HTTP 429)] {lastLine}", IsClassified: true);

        if (ContainsAny(joined, "ReadTimeout", "ConnectTimeout", "Read timed out", "timed out"))
            return new ClassifiedScraperFailure($"[Network Timeout] {lastLine}", IsClassified: true);

        if (ContainsAny(joined, "NameResolutionError", "Temporary failure in name resolution", "ConnectionError", "ConnectionRefusedError"))
            return new ClassifiedScraperFailure($"[Network Unreachable] {lastLine}", IsClassified: true);

        if (ContainsAny(joined, "ModuleNotFoundError", "ImportError"))
            return new ClassifiedScraperFailure($"[Python Environment Error] {lastLine}", IsClassified: true);

        return new ClassifiedScraperFailure(
            $"{sportLabel} scraper exited with code {exitCode}: {lastLine}",
            IsClassified: false);
    }

    private static string FormatCodeLabel(string code) => code switch
    {
        "PROXY_UNREACHABLE" => "Pi Proxy Unreachable",
        "DIRECT_BLOCKED_NO_PROXY" => "Blocked by Upstream (No Proxy)",
        "UPSTREAM_BLOCKED" => "Blocked by Upstream",
        "EMPTY_DATASET" => "Empty Dataset Preserved",
        "UNEXPECTED_ERROR" => "Scraper Error",
        _ => code.Replace('_', ' ')
    };

    private static bool ContainsAny(string text, params string[] needles) =>
        needles.Any(n => text.Contains(n, StringComparison.OrdinalIgnoreCase));

    private static string? FindLastMeaningfulLine(IReadOnlyList<string> lines)
    {
        for (var i = lines.Count - 1; i >= 0; i--)
        {
            var trimmed = lines[i]?.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed))
                return trimmed;
        }
        return null;
    }
}
