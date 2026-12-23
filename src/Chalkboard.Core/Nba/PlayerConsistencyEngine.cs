namespace Chalkboard.Core.Nba;

public sealed record PlayerGamePointDto(
    string GameId,
    string GameDate,
    string OpponentAbbreviation,
    int Pts,
    double Minutes,
    double GameScore,
    bool Won);

public sealed record PlayerConsistencyRowDto(
    int PlayerId,
    string PlayerName,
    int GamesCount,
    double AvgPts,
    double MedianPts,
    double FloorP20,
    double CeilingP80,
    int MinPts,
    int MaxPts,
    double StdDev,
    string Archetype,
    IReadOnlyList<PlayerGamePointDto> RecentPoints);

/// <summary>
/// Computes recent scoring floor/median/ceiling consistency profiles from PlayerGameLogs.
/// </summary>
public static class PlayerConsistencyEngine
{
    public static IReadOnlyList<PlayerConsistencyRowDto> BuildTeamConsistency(
        IReadOnlyList<PlayerGameLogDto> teamSeasonLogs,
        int lastNGames = 15,
        int topPlayers = 6)
    {
        if (teamSeasonLogs.Count == 0)
        {
            return [];
        }

        var rows = new List<PlayerConsistencyRowDto>();
        foreach (var g in teamSeasonLogs.Where(l => l.Minutes > 0).GroupBy(l => l.PlayerId))
        {
            var ordered = g
                .OrderBy(l => l.GameDate, StringComparer.Ordinal)
                .ThenBy(l => l.GameId, StringComparer.Ordinal)
                .ToList();

            if (ordered.Count < 4)
            {
                continue;
            }

            var avgMin = ordered.Average(l => l.Minutes);
            if (avgMin < 14.0)
            {
                continue;
            }

            var recent = ordered.TakeLast(lastNGames).ToList();
            var ptsList = recent.Select(l => (double)l.Pts).OrderBy(x => x).ToList();
            var avg = ptsList.Average();
            var median = Percentile(ptsList, 0.50);
            var p20 = Percentile(ptsList, 0.20);
            var p80 = Percentile(ptsList, 0.80);

            var variance = ptsList.Sum(x => (x - avg) * (x - avg)) / ptsList.Count;
            var stdDev = Math.Sqrt(variance);
            var cv = avg > 1.0 ? stdDev / avg : 0.0;
            var archetype = cv <= 0.24 ? "Steady Anchor" : cv >= 0.38 ? "Boom / Bust" : "Balanced";

            var points = recent
                .Select(l => new PlayerGamePointDto(
                    GameId: l.GameId,
                    GameDate: l.GameDate,
                    OpponentAbbreviation: ParseOpponent(l.Matchup),
                    Pts: l.Pts,
                    Minutes: l.Minutes,
                    GameScore: l.GameScore,
                    Won: string.Equals(l.WinLoss, "W", StringComparison.OrdinalIgnoreCase)))
                .ToList();

            rows.Add(new PlayerConsistencyRowDto(
                PlayerId: g.Key,
                PlayerName: ordered[^1].PlayerName,
                GamesCount: recent.Count,
                AvgPts: Math.Round(avg, 1),
                MedianPts: Math.Round(median, 1),
                FloorP20: Math.Round(p20, 1),
                CeilingP80: Math.Round(p80, 1),
                MinPts: recent.Min(l => l.Pts),
                MaxPts: recent.Max(l => l.Pts),
                StdDev: Math.Round(stdDev, 1),
                Archetype: archetype,
                RecentPoints: points));
        }

        return rows
            .OrderByDescending(r => r.AvgPts)
            .Take(topPlayers)
            .ToList();
    }

    private static double Percentile(List<double> sorted, double p)
    {
        if (sorted.Count == 0) return 0.0;
        if (sorted.Count == 1) return sorted[0];

        var idx = p * (sorted.Count - 1);
        var lo = (int)Math.Floor(idx);
        var hi = (int)Math.Ceiling(idx);
        if (lo == hi) return sorted[lo];
        var frac = idx - lo;
        return sorted[lo] * (1.0 - frac) + sorted[hi] * frac;
    }

    private static string ParseOpponent(string? matchup)
    {
        if (string.IsNullOrWhiteSpace(matchup)) return "OPP";
        var parts = matchup.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 0 ? parts[^1].ToUpperInvariant() : "OPP";
    }
}
