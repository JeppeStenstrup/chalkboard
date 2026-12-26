using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using Chalkboard.Core.Common;
using Chalkboard.Data.Ingestion;

namespace Chalkboard.Web.Http;

public static partial class LogoEndpoints
{
    public const string HttpClientName = "TeamLogos";
    private const int MaxSvgBytes = 512 * 1024;
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> FetchLocks = new(StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex("^[A-Za-z]{2,4}$", RegexOptions.CultureInvariant)]
    private static partial Regex AbbrRegex();

    public static IEndpointRouteBuilder MapLogoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/logos/{sport}/{abbr}.svg", HandleGetLogoAsync)
            .AllowAnonymous()
            .WithName("GetTeamLogo");

        return app;
    }

    private static async Task<IResult> HandleGetLogoAsync(
        string sport,
        string abbr,
        string? theme,
        HttpContext httpContext,
        IngestionOptions ingestionOptions,
        IHttpClientFactory httpClientFactory,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sport) || string.IsNullOrWhiteSpace(abbr))
            return Results.NotFound();

        var normalizedSport = sport.Trim().ToLowerInvariant();
        if (normalizedSport is not ("nba" or "nhl"))
            return Results.NotFound();

        var normalizedAbbr = abbr.Trim().ToUpperInvariant();
        if (!AbbrRegex().IsMatch(normalizedAbbr))
            return Results.NotFound();

        var isNhl = normalizedSport == "nhl";
        var isDark = !string.Equals(theme?.Trim(), "light", StringComparison.OrdinalIgnoreCase);

        var upstreamUrl = isNhl
            ? TeamLogoUrls.ForNhl(normalizedAbbr, isDark)
            : TeamLogoUrls.ForNba(null, normalizedAbbr);

        if (string.IsNullOrWhiteSpace(upstreamUrl))
            return Results.NotFound();

        var baseDir = Path.GetFullPath(isNhl ? ingestionOptions.NhlScraperDataDir : ingestionOptions.ScraperDataDir);
        var logosDir = Path.Combine(baseDir, "logos");
        var fileName = isNhl
            ? $"{normalizedAbbr}_{(isDark ? "dark" : "light")}.svg"
            : $"{normalizedAbbr}.svg";
        var filePath = Path.Combine(logosDir, fileName);

        if (!File.Exists(filePath) || new FileInfo(filePath).Length == 0)
        {
            var fetched = await FetchAndCacheAsync(
                filePath,
                logosDir,
                upstreamUrl,
                httpClientFactory,
                loggerFactory.CreateLogger("Chalkboard.Web.Http.LogoEndpoints"),
                ct);

            if (!fetched)
                return Results.NotFound();
        }

        var info = new FileInfo(filePath);
        if (!info.Exists || info.Length == 0)
            return Results.NotFound();

        var etag = $"\"{info.Length:x}-{info.LastWriteTimeUtc.Ticks:x}\"";
        httpContext.Response.Headers.ETag = etag;
        httpContext.Response.Headers.CacheControl = "public, max-age=604800, stale-while-revalidate=86400";
        httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
        httpContext.Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'";

        var ifNoneMatch = httpContext.Request.Headers.IfNoneMatch.ToString();
        if (!string.IsNullOrEmpty(ifNoneMatch)
            && string.Equals(ifNoneMatch.Trim(), etag, StringComparison.Ordinal))
        {
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        return Results.File(filePath, contentType: "image/svg+xml");
    }

    private static async Task<bool> FetchAndCacheAsync(
        string filePath,
        string logosDir,
        string upstreamUrl,
        IHttpClientFactory httpClientFactory,
        ILogger logger,
        CancellationToken ct)
    {
        var gate = FetchLocks.GetOrAdd(filePath, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (File.Exists(filePath) && new FileInfo(filePath).Length > 0)
                return true;

            Directory.CreateDirectory(logosDir);

            using var client = httpClientFactory.CreateClient(HttpClientName);
            using var resp = await client.GetAsync(upstreamUrl, ct);
            if (!resp.IsSuccessStatusCode)
            {
                logger.LogWarning("Upstream logo fetch returned {StatusCode} for {Url}", (int)resp.StatusCode, upstreamUrl);
                return false;
            }

            var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length == 0 || bytes.Length > MaxSvgBytes || !LooksLikeSvg(bytes))
            {
                logger.LogWarning("Rejected invalid SVG payload ({Bytes} bytes) from {Url}", bytes.Length, upstreamUrl);
                return false;
            }

            var tmpPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
            await File.WriteAllBytesAsync(tmpPath, bytes, ct);
            File.Move(tmpPath, filePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to fetch and cache logo from {Url}", upstreamUrl);
            return false;
        }
        finally
        {
            gate.Release();
        }
    }

    private static bool LooksLikeSvg(byte[] bytes)
    {
        var sampleLen = Math.Min(bytes.Length, 1024);
        var head = Encoding.UTF8.GetString(bytes, 0, sampleLen);
        return head.Contains("<svg", StringComparison.OrdinalIgnoreCase);
    }
}
