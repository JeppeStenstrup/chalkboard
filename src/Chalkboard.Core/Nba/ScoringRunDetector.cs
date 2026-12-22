using System.Text.RegularExpressions;

namespace Chalkboard.Core.Nba;

public sealed record ScoringEventPoint(
    int ActionNumber,
    int Period,
    int ScoreHome,
    int ScoreAway,
    string? TeamAbbreviation);

public static partial class ScoringRunDetector
{
    [GeneratedRegex(@"PT(?:(?<m>\d+)M)?(?<s>\d+(?:\.\d+)?)S", RegexOptions.IgnoreCase)]
    private static partial Regex IsoClockRegex();

    public static bool IsClutchSituation(bool flaggedClutch, int period, double? secondsRemaining, int scoreMargin) =>
        flaggedClutch || (period >= 4 && secondsRemaining is <= 300.0 && Math.Abs(scoreMargin) <= 5);

    public static string FormatClock(string? rawClock)
    {
        if (string.IsNullOrWhiteSpace(rawClock))
        {
            return "--:--";
        }

        var match = IsoClockRegex().Match(rawClock);
        if (!match.Success)
        {
            return rawClock;
        }

        var minutes = match.Groups["m"].Success ? int.Parse(match.Groups["m"].Value) : 0;
        var seconds = (int)Math.Floor(double.Parse(match.Groups["s"].Value, System.Globalization.CultureInfo.InvariantCulture));
        return $"{minutes}:{seconds:00}";
    }

    /// <summary>
    /// Identifies high-leverage scoring runs (default: one team outscores the opponent by >= 8 points
    /// while conceding at most 2 points in a contiguous scoring window) and maps each participating
    /// ActionNumber to a human-readable run label (e.g. "DEN 10-0 run").
    /// </summary>
    public static Dictionary<int, string> DetectRuns(
        IReadOnlyList<ScoringEventPoint> events,
        string homeLabel,
        string awayLabel,
        int minRunPoints = 8,
        int maxOpponentPoints = 2)
    {
        var result = new Dictionary<int, string>();
        if (events.Count < 2)
        {
            return result;
        }

        // Extract only events where the score actually changed.
        var scoringChanges = new List<(int ActionNumber, int HomeDelta, int AwayDelta)>();
        var prevHome = 0;
        var prevAway = 0;
        foreach (var ev in events)
        {
            var dh = ev.ScoreHome - prevHome;
            var da = ev.ScoreAway - prevAway;
            if (dh > 0 || da > 0)
            {
                scoringChanges.Add((ev.ActionNumber, Math.Max(0, dh), Math.Max(0, da)));
            }

            prevHome = ev.ScoreHome;
            prevAway = ev.ScoreAway;
        }

        var i = 0;
        while (i < scoringChanges.Count)
        {
            var homePts = 0;
            var awayPts = 0;
            var bestEnd = -1;
            var bestLabel = string.Empty;

            for (var j = i; j < scoringChanges.Count; j++)
            {
                homePts += scoringChanges[j].HomeDelta;
                awayPts += scoringChanges[j].AwayDelta;

                if (homePts >= minRunPoints && awayPts <= maxOpponentPoints)
                {
                    bestEnd = j;
                    bestLabel = $"{homeLabel} {homePts}-{awayPts} run";
                }
                else if (awayPts >= minRunPoints && homePts <= maxOpponentPoints)
                {
                    bestEnd = j;
                    bestLabel = $"{awayLabel} {awayPts}-{homePts} run";
                }
                else if (homePts > maxOpponentPoints && awayPts > maxOpponentPoints)
                {
                    break;
                }
            }

            if (bestEnd >= i)
            {
                for (var k = i; k <= bestEnd; k++)
                {
                    result[scoringChanges[k].ActionNumber] = bestLabel;
                }

                i = bestEnd + 1;
            }
            else
            {
                i++;
            }
        }

        return result;
    }
}
