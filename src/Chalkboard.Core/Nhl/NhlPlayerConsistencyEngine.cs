namespace Chalkboard.Core.Nhl;

public sealed record NhlPlayerConsistencyRowDto(
    int PlayerId,
    string PlayerName,
    int GamesCount,
    double AvgPoints,
    double FloorP20Points,
    double CeilingP80Points,
    double AvgShots,
    double ReliabilityScore,
    string ProfileBadge);

public static class NhlPlayerConsistencyEngine
{
    public static IReadOnlyList<NhlPlayerConsistencyRowDto> BuildTeamConsistency(
        IReadOnlyList<NhlSkaterGameLogDto> logs,
        int topN = 8)
    {
        return logs
            .GroupBy(l => (l.PlayerId, l.PlayerName))
            .Where(g => g.Count() >= 5)
            .Select(g =>
            {
                var pts = g.Select(x => (double)x.Points).OrderBy(x => x).ToList();
                var avgPts = pts.Average();
                var avgSog = g.Average(x => x.Shots);
                var p20 = Percentile(pts, 0.20);
                var p80 = Percentile(pts, 0.80);
                var iqr = p80 - p20;
                var rel = Math.Clamp(100.0 - iqr * 28.0, 20.0, 96.0);
                var badge = avgPts >= 0.9 ? "Top-Line Engine" : rel >= 70 ? "Steady Floor" : "Streaky Scorer";
                return new NhlPlayerConsistencyRowDto(
                    g.Key.PlayerId,
                    g.Key.PlayerName,
                    g.Count(),
                    Math.Round(avgPts, 2),
                    Math.Round(p20, 1),
                    Math.Round(p80, 1),
                    Math.Round(avgSog, 1),
                    Math.Round(rel, 0),
                    badge);
            })
            .OrderByDescending(r => r.AvgPoints)
            .Take(topN)
            .ToList();
    }

    private static double Percentile(List<double> sorted, double p)
    {
        if (sorted.Count == 0) return 0;
        var idx = (sorted.Count - 1) * p;
        var lo = (int)Math.Floor(idx);
        var hi = (int)Math.Ceiling(idx);
        if (lo == hi) return sorted[lo];
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (idx - lo);
    }
}
