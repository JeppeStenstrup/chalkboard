using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chalkboard.Data.Dna;

/// <summary>
/// Singleton backend-only scoreboard poller for Active-Window Live Game Pulse (#244).
/// Makes at most 1 lightweight CDN GET per active league per cycle (0 HTTP calls off-hours),
/// upserts changed rows into <c>LiveGameStates</c>, and emits PostgreSQL <c>pg_notify</c>
/// so <c>Chalkboard.Web</c> pushes live updates to all connected Blazor circuits with zero per-user polling.
/// </summary>
public sealed class LiveGamePulseService : IDisposable
{
    public const string NotifyChannel = "chalkboard_live_scores";

    private const string EspnNbaScoreboardUrl = "https://site.api.espn.com/apis/site/v2/sports/basketball/nba/scoreboard";
    private const string NhlScoreboardUrl = "https://api-web.nhle.com/v1/score/now";

    private static readonly TimeSpan PreGameWindow = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan PostTipWindow = TimeSpan.FromHours(4);
    private static readonly TimeSpan CircuitBreakDuration = TimeSpan.FromMinutes(30);

    private static readonly Dictionary<string, string> EspnNbaAbbrevMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["GS"] = "GSW",
        ["NO"] = "NOP",
        ["NY"] = "NYK",
        ["SA"] = "SAS",
        ["UTAH"] = "UTA",
        ["WSH"] = "WAS"
    };

    private readonly IDbContextFactory<ChalkboardDbContext> _dbFactory;
    private readonly ILogger<LiveGamePulseService> _logger;
    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, FeedCircuitState> _feedStates = new(StringComparer.OrdinalIgnoreCase);

    public LiveGamePulseService(
        IDbContextFactory<ChalkboardDbContext> dbFactory,
        ILogger<LiveGamePulseService> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Weakside-LivePulse/1.0 (+https://weakside.app)");
    }

    public async Task<(bool NbaActive, bool NhlActive)> HasActiveWindowAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(nowUtc);
        var validDates = new[]
        {
            today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            today.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        };

        // Check existing live rows first so in-progress games always finish to Final.
        var recentCutoff = nowUtc.AddHours(-4);
        var existingLiveSports = await db.LiveGameStates
            .AsNoTracking()
            .Where(g => g.GameStatus == 2 && g.UpdatedUtc >= recentCutoff)
            .Select(g => g.Sport)
            .Distinct()
            .ToListAsync(cancellationToken);

        var nbaActive = existingLiveSports.Contains("NBA", StringComparer.OrdinalIgnoreCase);
        var nhlActive = existingLiveSports.Contains("NHL", StringComparer.OrdinalIgnoreCase);

        if (!nbaActive)
        {
            var nbaGames = await db.ScheduledGames
                .AsNoTracking()
                .Where(g => validDates.Contains(g.GameDate))
                .Select(g => new { g.GameStatus, g.GameTimeUtc })
                .ToListAsync(cancellationToken);

            nbaActive = nbaGames.Any(g => g.GameStatus == 2 || IsWithinActiveWindow(g.GameTimeUtc, nowUtc));
        }

        if (!nhlActive)
        {
            var nhlGames = await db.NhlGames
                .AsNoTracking()
                .Where(g => validDates.Contains(g.GameDate))
                .Select(g => new { g.GameStatus, g.GameTimeUtc })
                .ToListAsync(cancellationToken);

            nhlActive = nhlGames.Any(g => g.GameStatus == 2 || IsWithinActiveWindow(g.GameTimeUtc, nowUtc));
        }

        return (nbaActive, nhlActive);
    }

    public async Task<Result<string>> PollOnceAsync(
        bool forceEvenIfDormant = false,
        CancellationToken cancellationToken = default)
    {
        var (nbaActive, nhlActive) = await HasActiveWindowAsync(cancellationToken);

        if (!forceEvenIfDormant && !nbaActive && !nhlActive)
        {
            return Result.Success("Dormant window (0 HTTP requests).");
        }

        var parsedGames = new List<LiveGameStateEntity>();
        var notes = new List<string>();

        if (forceEvenIfDormant || nbaActive)
        {
            var (ok, games, note) = await FetchEspnNbaAsync(cancellationToken);
            parsedGames.AddRange(games);
            notes.Add($"NBA: {note}");
            if (!ok) _logger.LogWarning("LiveGamePulse NBA poll warning: {Note}", note);
        }

        if (forceEvenIfDormant || nhlActive)
        {
            var (ok, games, note) = await FetchNhlAsync(cancellationToken);
            parsedGames.AddRange(games);
            notes.Add($"NHL: {note}");
            if (!ok) _logger.LogWarning("LiveGamePulse NHL poll warning: {Note}", note);
        }

        var changedCount = 0;
        var liveCount = parsedGames.Count(g => g.GameStatus == 2);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var nowUtc = DateTime.UtcNow;

        if (parsedGames.Count > 0)
        {
            var keys = parsedGames.Select(g => g.GameKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var existingMap = await db.LiveGameStates
                .Where(x => keys.Contains(x.GameKey))
                .ToDictionaryAsync(x => x.GameKey, StringComparer.OrdinalIgnoreCase, cancellationToken);

            foreach (var incoming in parsedGames)
            {
                if (existingMap.TryGetValue(incoming.GameKey, out var existing))
                {
                    var changed = existing.AwayScore != incoming.AwayScore
                        || existing.HomeScore != incoming.HomeScore
                        || existing.GameStatus != incoming.GameStatus
                        || !string.Equals(existing.StatusText, incoming.StatusText, StringComparison.Ordinal)
                        || existing.Period != incoming.Period
                        || !string.Equals(existing.Clock, incoming.Clock, StringComparison.Ordinal)
                        || existing.IsClutch != incoming.IsClutch
                        || !string.Equals(existing.ClutchLabel, incoming.ClutchLabel, StringComparison.Ordinal);

                    if (changed)
                    {
                        existing.GameId = incoming.GameId;
                        existing.AwayScore = incoming.AwayScore;
                        existing.HomeScore = incoming.HomeScore;
                        existing.GameStatus = incoming.GameStatus;
                        existing.StatusText = incoming.StatusText;
                        existing.Period = incoming.Period;
                        existing.Clock = incoming.Clock;
                        existing.IsClutch = incoming.IsClutch;
                        existing.ClutchLabel = incoming.ClutchLabel;
                        existing.UpdatedUtc = nowUtc;
                        changedCount++;
                    }
                }
                else
                {
                    incoming.UpdatedUtc = nowUtc;
                    db.LiveGameStates.Add(incoming);
                    changedCount++;
                }
            }

            if (changedCount > 0)
            {
                await db.SaveChangesAsync(cancellationToken);

                var payload = $"updated:{changedCount}:live:{liveCount}";
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_notify({NotifyChannel}, {payload});",
                    cancellationToken);
            }
        }

        // Prune stale live rows older than 2 days.
        var pruneCutoff = nowUtc.AddDays(-2);
        await db.LiveGameStates
            .Where(x => x.UpdatedUtc < pruneCutoff)
            .ExecuteDeleteAsync(cancellationToken);

        return Result.Success($"{string.Join(" · ", notes)} · {changedCount} updated ({liveCount} live)");
    }

    public async Task<IReadOnlyList<LiveGameStateDto>> GetCurrentLiveGamesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var cutoff = DateTime.UtcNow.AddHours(-30);

        return await db.LiveGameStates
            .AsNoTracking()
            .Where(g => g.UpdatedUtc >= cutoff)
            .OrderByDescending(g => g.GameStatus == 2)
            .ThenByDescending(g => g.UpdatedUtc)
            .Select(g => new LiveGameStateDto(
                g.GameKey,
                g.Sport,
                g.GameId,
                g.GameDate,
                g.AwayTeamAbbreviation,
                g.HomeTeamAbbreviation,
                g.AwayScore,
                g.HomeScore,
                g.GameStatus,
                g.StatusText,
                g.Period,
                g.Clock,
                g.IsClutch,
                g.ClutchLabel,
                g.UpdatedUtc))
            .ToListAsync(cancellationToken);
    }

    private async Task<(bool Ok, List<LiveGameStateEntity> Games, string Note)> FetchEspnNbaAsync(CancellationToken ct)
    {
        var state = _feedStates.GetOrAdd("NBA", _ => new FeedCircuitState());
        if (state.CircuitOpenUntilUtc > DateTime.UtcNow)
        {
            return (true, [], "circuit-open");
        }

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, EspnNbaScoreboardUrl);
            if (!string.IsNullOrWhiteSpace(state.ETag))
            {
                req.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(state.ETag));
            }

            using var resp = await _http.SendAsync(req, ct);
            if (resp.StatusCode == HttpStatusCode.NotModified)
            {
                state.ConsecutiveErrors = 0;
                return (true, [], "304 unchanged");
            }

            if (!resp.IsSuccessStatusCode)
            {
                RecordFailure(state);
                return (false, [], $"HTTP {(int)resp.StatusCode}");
            }

            if (resp.Headers.ETag is not null)
                state.ETag = resp.Headers.ETag.Tag;

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var games = new List<LiveGameStateEntity>();

            if (doc.RootElement.TryGetProperty("events", out var eventsEl) && eventsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var ev in eventsEl.EnumerateArray())
                {
                    var gameId = ev.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
                    var dateRaw = ev.TryGetProperty("date", out var dateEl) ? dateEl.GetString() : null;
                    var gameDate = ResolveUsEasternDate(dateRaw);

                    if (!ev.TryGetProperty("competitions", out var compsEl) || compsEl.GetArrayLength() == 0)
                        continue;

                    var comp = compsEl[0];
                    if (!comp.TryGetProperty("competitors", out var competitorsEl) || competitorsEl.ValueKind != JsonValueKind.Array)
                        continue;

                    string away = "", home = "";
                    int? awayScore = null, homeScore = null;

                    foreach (var c in competitorsEl.EnumerateArray())
                    {
                        var homeAway = c.TryGetProperty("homeAway", out var haEl) ? haEl.GetString() : null;
                        var abbrev = c.TryGetProperty("team", out var tEl) && tEl.TryGetProperty("abbreviation", out var aEl)
                            ? NormalizeNbaAbbrev(aEl.GetString())
                            : "";
                        int? score = c.TryGetProperty("score", out var sEl) && int.TryParse(sEl.GetString(), out var parsedScore)
                            ? parsedScore
                            : null;

                        if (string.Equals(homeAway, "home", StringComparison.OrdinalIgnoreCase))
                        {
                            home = abbrev;
                            homeScore = score;
                        }
                        else if (string.Equals(homeAway, "away", StringComparison.OrdinalIgnoreCase))
                        {
                            away = abbrev;
                            awayScore = score;
                        }
                    }

                    if (string.IsNullOrWhiteSpace(away) || string.IsNullOrWhiteSpace(home))
                        continue;

                    var status = 1;
                    var statusText = "Scheduled";
                    int? period = null;
                    string? clock = null;

                    if (comp.TryGetProperty("status", out var stEl))
                    {
                        if (stEl.TryGetProperty("period", out var pEl) && pEl.TryGetInt32(out var pVal) && pVal > 0)
                            period = pVal;

                        if (stEl.TryGetProperty("displayClock", out var cEl))
                            clock = cEl.GetString();

                        if (stEl.TryGetProperty("type", out var typeEl))
                        {
                            var stState = typeEl.TryGetProperty("state", out var stateEl) ? stateEl.GetString() : null;
                            status = stState switch
                            {
                                "in" => 2,
                                "post" => 3,
                                _ => 1
                            };

                            if (typeEl.TryGetProperty("shortDetail", out var sdEl) && !string.IsNullOrWhiteSpace(sdEl.GetString()))
                                statusText = sdEl.GetString()!;
                        }
                    }

                    var isClutch = false;
                    string? clutchLabel = null;
                    if (status == 2 && period is >= 4 && awayScore.HasValue && homeScore.HasValue)
                    {
                        var clockSec = ParseClockSeconds(clock);
                        var margin = Math.Abs(homeScore.Value - awayScore.Value);
                        if (margin <= 5 && (period > 4 || clockSec <= 300))
                        {
                            isClutch = true;
                            clutchLabel = period > 4 ? $"OT CLUTCH" : "CLUTCH";
                        }
                    }

                    var gameKey = BuildGameKey("NBA", gameDate, away, home);
                    games.Add(new LiveGameStateEntity
                    {
                        GameKey = gameKey,
                        Sport = "NBA",
                        GameId = Truncate(gameId, 16),
                        GameDate = gameDate,
                        AwayTeamAbbreviation = away,
                        HomeTeamAbbreviation = home,
                        AwayScore = status == 1 ? null : awayScore,
                        HomeScore = status == 1 ? null : homeScore,
                        GameStatus = status,
                        StatusText = Truncate(statusText, 64),
                        Period = period,
                        Clock = TruncateNullable(clock, 24),
                        IsClutch = isClutch,
                        ClutchLabel = clutchLabel
                    });
                }
            }

            state.ConsecutiveErrors = 0;
            return (true, games, $"{games.Count} game(s)");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            RecordFailure(state);
            return (false, [], ex.Message);
        }
    }

    private async Task<(bool Ok, List<LiveGameStateEntity> Games, string Note)> FetchNhlAsync(CancellationToken ct)
    {
        var state = _feedStates.GetOrAdd("NHL", _ => new FeedCircuitState());
        if (state.CircuitOpenUntilUtc > DateTime.UtcNow)
        {
            return (true, [], "circuit-open");
        }

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, NhlScoreboardUrl);
            if (!string.IsNullOrWhiteSpace(state.ETag))
            {
                req.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(state.ETag));
            }

            using var resp = await _http.SendAsync(req, ct);
            if (resp.StatusCode == HttpStatusCode.NotModified)
            {
                state.ConsecutiveErrors = 0;
                return (true, [], "304 unchanged");
            }

            if (!resp.IsSuccessStatusCode)
            {
                RecordFailure(state);
                return (false, [], $"HTTP {(int)resp.StatusCode}");
            }

            if (resp.Headers.ETag is not null)
                state.ETag = resp.Headers.ETag.Tag;

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var games = new List<LiveGameStateEntity>();

            var currentDate = doc.RootElement.TryGetProperty("currentDate", out var cdEl)
                ? cdEl.GetString() ?? DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (doc.RootElement.TryGetProperty("games", out var gamesEl) && gamesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var g in gamesEl.EnumerateArray())
                {
                    var gameId = g.TryGetProperty("id", out var idEl) ? idEl.ToString() : "";
                    var gameDate = g.TryGetProperty("gameDate", out var gdEl) && !string.IsNullOrWhiteSpace(gdEl.GetString())
                        ? gdEl.GetString()!
                        : currentDate;

                    var away = g.TryGetProperty("awayTeam", out var aEl) && aEl.TryGetProperty("abbrev", out var aaEl)
                        ? (aaEl.GetString() ?? "").ToUpperInvariant()
                        : "";
                    var home = g.TryGetProperty("homeTeam", out var hEl) && hEl.TryGetProperty("abbrev", out var haEl)
                        ? (haEl.GetString() ?? "").ToUpperInvariant()
                        : "";

                    if (string.IsNullOrWhiteSpace(away) || string.IsNullOrWhiteSpace(home))
                        continue;

                    int? awayScore = g.TryGetProperty("awayTeam", out var aScEl) && aScEl.TryGetProperty("score", out var asv) && asv.TryGetInt32(out var av)
                        ? av : null;
                    int? homeScore = g.TryGetProperty("homeTeam", out var hScEl) && hScEl.TryGetProperty("score", out var hsv) && hsv.TryGetInt32(out var hv)
                        ? hv : null;

                    var gameState = g.TryGetProperty("gameState", out var gsEl) ? gsEl.GetString() ?? "FUT" : "FUT";
                    var status = gameState switch
                    {
                        "LIVE" or "CRIT" => 2,
                        "FINAL" or "OFF" => 3,
                        _ => 1
                    };

                    int? period = g.TryGetProperty("period", out var pEl) && pEl.TryGetInt32(out var pVal) && pVal > 0
                        ? pVal : null;
                    string? clock = null;
                    var inIntermission = false;
                    if (g.TryGetProperty("clock", out var clEl) && clEl.ValueKind == JsonValueKind.Object)
                    {
                        if (clEl.TryGetProperty("timeRemaining", out var trEl))
                            clock = trEl.GetString();
                        if (clEl.TryGetProperty("inIntermission", out var intEl) && intEl.ValueKind == JsonValueKind.True)
                            inIntermission = true;
                    }

                    var statusText = status switch
                    {
                        3 => period > 3 ? "Final/OT" : "Final",
                        2 when inIntermission && period.HasValue => $"P{period} INT",
                        2 when period.HasValue && !string.IsNullOrWhiteSpace(clock) => period > 3 ? $"OT {clock}" : $"P{period} {clock}",
                        2 => "Live",
                        _ => "Scheduled"
                    };

                    var isClutch = false;
                    string? clutchLabel = null;
                    if (status == 2 && period.HasValue && awayScore.HasValue && homeScore.HasValue)
                    {
                        var margin = Math.Abs(homeScore.Value - awayScore.Value);
                        var clockSec = ParseClockSeconds(clock);
                        if (period >= 4)
                        {
                            isClutch = true;
                            clutchLabel = "OT WATCH";
                        }
                        else if (period == 3 && !inIntermission && clockSec <= 300 && margin <= 1)
                        {
                            isClutch = true;
                            clutchLabel = "CLUTCH";
                        }
                    }

                    var gameKey = BuildGameKey("NHL", gameDate, away, home);
                    games.Add(new LiveGameStateEntity
                    {
                        GameKey = gameKey,
                        Sport = "NHL",
                        GameId = Truncate(gameId, 16),
                        GameDate = gameDate,
                        AwayTeamAbbreviation = away,
                        HomeTeamAbbreviation = home,
                        AwayScore = status == 1 ? null : awayScore,
                        HomeScore = status == 1 ? null : homeScore,
                        GameStatus = status,
                        StatusText = Truncate(statusText, 64),
                        Period = period,
                        Clock = TruncateNullable(clock, 24),
                        IsClutch = isClutch,
                        ClutchLabel = clutchLabel
                    });
                }
            }

            state.ConsecutiveErrors = 0;
            return (true, games, $"{games.Count} game(s)");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            RecordFailure(state);
            return (false, [], ex.Message);
        }
    }

    public static string BuildGameKey(string sport, string gameDate, string away, string home) =>
        $"{sport.ToUpperInvariant()}:{gameDate}:{away.ToUpperInvariant()}@{home.ToUpperInvariant()}";

    private static bool IsWithinActiveWindow(string? gameTimeUtcRaw, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(gameTimeUtcRaw))
            return false;

        if (!DateTimeOffset.TryParse(gameTimeUtcRaw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            return false;

        var tipUtc = parsed.UtcDateTime;
        return nowUtc >= tipUtc - PreGameWindow && nowUtc <= tipUtc + PostTipWindow;
    }

    private static string NormalizeNbaAbbrev(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var upper = raw.Trim().ToUpperInvariant();
        return EspnNbaAbbrevMap.TryGetValue(upper, out var mapped) ? mapped : upper;
    }

    private static string ResolveUsEasternDate(string? isoUtc)
    {
        if (string.IsNullOrWhiteSpace(isoUtc)
            || !DateTimeOffset.TryParse(isoUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
        {
            return DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        // NBA game dates follow US Eastern time (UTC-5 standard approximation keeps late ET games on their slate date).
        var etDate = dto.UtcDateTime.AddHours(-5);
        return etDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static int ParseClockSeconds(string? clock)
    {
        if (string.IsNullOrWhiteSpace(clock))
            return int.MaxValue;

        var trimmed = clock.Trim();
        var colonIdx = trimmed.IndexOf(':');
        if (colonIdx > 0
            && int.TryParse(trimmed[..colonIdx], out var mins)
            && double.TryParse(trimmed[(colonIdx + 1)..], CultureInfo.InvariantCulture, out var secs))
        {
            return mins * 60 + (int)Math.Floor(secs);
        }

        if (double.TryParse(trimmed, CultureInfo.InvariantCulture, out var justSecs))
            return (int)Math.Floor(justSecs);

        return int.MaxValue;
    }

    private static void RecordFailure(FeedCircuitState state)
    {
        state.ConsecutiveErrors++;
        if (state.ConsecutiveErrors >= 3)
        {
            state.CircuitOpenUntilUtc = DateTime.UtcNow + CircuitBreakDuration;
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string? TruncateNullable(string? value, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : (value.Length <= maxLength ? value : value[..maxLength]);

    public void Dispose() => _http.Dispose();

    private sealed class FeedCircuitState
    {
        public string? ETag { get; set; }
        public int ConsecutiveErrors { get; set; }
        public DateTime CircuitOpenUntilUtc { get; set; } = DateTime.MinValue;
    }
}
