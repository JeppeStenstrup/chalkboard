using System.Collections.Concurrent;
using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Data.Dna;

namespace Chalkboard.Web.State;

/// <summary>
/// Singleton in-memory live scoreboard cache shared across all Blazor Server circuits.
/// Populated by <see cref="LiveScoreboardListenerService"/> via PostgreSQL <c>LISTEN/NOTIFY</c>
/// so zero per-user polling is ever performed.
/// </summary>
public sealed class LiveScoreboardState
{
    private readonly ConcurrentDictionary<string, LiveGameStateDto> _byKey = new(StringComparer.OrdinalIgnoreCase);

    public event Action? OnUpdated;

    public DateTime? LastSyncedUtc { get; private set; }

    public void ReplaceAll(IReadOnlyList<LiveGameStateDto> items)
    {
        var nextKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            nextKeys.Add(item.GameKey);
            _byKey[item.GameKey] = item;
        }

        foreach (var existingKey in _byKey.Keys)
        {
            if (!nextKeys.Contains(existingKey))
                _byKey.TryRemove(existingKey, out _);
        }

        LastSyncedUtc = DateTime.UtcNow;
        OnUpdated?.Invoke();
    }

    public LiveGameStateDto? TryGetForGame(
        SportKind sport,
        string gameDate,
        string awayAbbrev,
        string homeAbbrev)
    {
        if (string.IsNullOrWhiteSpace(awayAbbrev) || string.IsNullOrWhiteSpace(homeAbbrev))
            return null;

        var sportCode = sport == SportKind.Nhl ? "NHL" : "NBA";
        var key = LiveGamePulseService.BuildGameKey(sportCode, gameDate, awayAbbrev, homeAbbrev);
        if (_byKey.TryGetValue(key, out var exact))
            return exact;

        // Fallback match by sport + matchup in case UTC/ET slate date differs by 1 day around midnight.
        foreach (var item in _byKey.Values)
        {
            if (string.Equals(item.Sport, sportCode, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.AwayTeamAbbreviation, awayAbbrev, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.HomeTeamAbbreviation, homeAbbrev, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }

        return null;
    }

    public int GetLiveCount(SportKind sport)
    {
        var sportCode = sport == SportKind.Nhl ? "NHL" : "NBA";
        return _byKey.Values.Count(g =>
            string.Equals(g.Sport, sportCode, StringComparison.OrdinalIgnoreCase)
            && g.GameStatus == 2);
    }

    public int GetClutchCount(SportKind sport)
    {
        var sportCode = sport == SportKind.Nhl ? "NHL" : "NBA";
        return _byKey.Values.Count(g =>
            string.Equals(g.Sport, sportCode, StringComparison.OrdinalIgnoreCase)
            && g.GameStatus == 2
            && g.IsClutch);
    }
}
