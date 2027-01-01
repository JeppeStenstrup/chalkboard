using System.Globalization;
using System.Text;
using Chalkboard.Core.Common;

namespace Chalkboard.Core.Dna;

/// <summary>
/// Formats clean, zero-clutter Reddit Markdown summaries for Pre-Game and Post-Game threads.
/// </summary>
public static class RedditMarkdownFormatter
{
    public static string FormatGameBreakdown(GameShareCardData data, string gameUrl)
    {
        var sb = new StringBuilder(1024);

        if (data.IsCompleted && data.Autopsy is { } autopsy)
        {
            var verdict = autopsy.WasUpset ? "Upset" : autopsy.PredictionCorrect ? "Expected" : "Toss-Up";
            sb.AppendLine($"### {data.Sport.DisplayName()} Post-Game Autopsy: {data.AwayTeam} {data.AwayScore} - {data.HomeScore} {data.HomeTeam} ({verdict})");
            sb.AppendLine();
            sb.AppendLine($"**{autopsy.OutcomeHeadline}**");
            if (!string.IsNullOrWhiteSpace(autopsy.WhyItHappenedSummary))
            {
                sb.AppendLine(autopsy.WhyItHappenedSummary);
            }
            sb.AppendLine();

            var fav = autopsy.PreGamePrediction.FavoredTeamAbbreviation;
            var favPct = Math.Max(autopsy.PreGamePrediction.HomeWinProbabilityPct, autopsy.PreGamePrediction.AwayWinProbabilityPct);
            var margin = Math.Abs(autopsy.PreGamePrediction.ProjectedHomeMargin);
            sb.AppendLine($"- **Frozen Pre-Game Pick:** {fav} ({favPct.ToString("0.0", CultureInfo.InvariantCulture)}%, by {margin.ToString("0.0", CultureInfo.InvariantCulture)} {autopsy.PreGamePrediction.MarginUnit})");
            if (data.ModelAccuracy is { GradedCount: > 0 } acc)
            {
                var partialNote = acc.IsPartialCurrentSeason && !string.IsNullOrWhiteSpace(acc.TrackingSinceDate)
                    ? $" — since {acc.TrackingSinceDate}, partial season"
                    : string.Empty;
                sb.AppendLine($"- **Season Model Track Record:** {acc.AccuracyPct.ToString("0.0", CultureInfo.InvariantCulture)}% ({acc.CorrectCount}/{acc.GradedCount} graded games{partialNote})");
            }
            sb.AppendLine();

            if (autopsy.GradedKeys.Count > 0)
            {
                sb.AppendLine("| Team | Pre-Game Key | Target | Actual | Verdict |");
                sb.AppendLine("|:---|:---|:---|:---|:---|");
                foreach (var gk in autopsy.GradedKeys)
                {
                    sb.AppendLine($"| **{gk.Key.TeamAbbreviation}** | {Clean(gk.Key.Title)} | {Clean(gk.Key.TargetDescription)} | {Clean(gk.ActualDisplay)} | **{gk.Verdict}** |");
                }
                sb.AppendLine();
            }

            if (autopsy.ExpectedVsActualStats.Count > 0)
            {
                sb.AppendLine($"| DNA Metric | {data.AwayTeam} Avg / Game | {data.HomeTeam} Avg / Game |");
                sb.AppendLine("|:---|---:|---:|");
                foreach (var row in autopsy.ExpectedVsActualStats.Take(5))
                {
                    sb.AppendLine($"| {Clean(row.Label)} | {Clean(row.AwayExpected)} / **{Clean(row.AwayActual)}** | {Clean(row.HomeExpected)} / **{Clean(row.HomeActual)}** |");
                }
                sb.AppendLine();
            }
        }
        else
        {
            var pred = data.Clash.Prediction;
            sb.AppendLine($"### {data.Sport.DisplayName()} Pre-Game Blueprint: {data.AwayTeam} ({data.AwayRecord}) @ {data.HomeTeam} ({data.HomeRecord})");
            sb.AppendLine();
            sb.AppendLine($"- **Weakside Projection:** **{pred.FavoredTeamAbbreviation}** ({Math.Max(pred.HomeWinProbabilityPct, pred.AwayWinProbabilityPct).ToString("0.0", CultureInfo.InvariantCulture)}%, by {Math.Abs(pred.ProjectedHomeMargin).ToString("0.0", CultureInfo.InvariantCulture)} {pred.MarginUnit}) · Volatility: {pred.VolatilityLabel}");
            if (data.ModelAccuracy is { GradedCount: > 0 } acc)
            {
                var partialNote = acc.IsPartialCurrentSeason && !string.IsNullOrWhiteSpace(acc.TrackingSinceDate)
                    ? $" — since {acc.TrackingSinceDate}, partial season"
                    : string.Empty;
                sb.AppendLine($"- **Season Model Track Record:** {acc.AccuracyPct.ToString("0.0", CultureInfo.InvariantCulture)}% ({acc.CorrectCount}/{acc.GradedCount} graded games{partialNote})");
            }
            sb.AppendLine();

            var clashes = (data.Clash.LookOutForAlerts.Count > 0 ? data.Clash.LookOutForAlerts : data.Clash.AllClashes).Take(3).ToList();
            if (clashes.Count > 0)
            {
                sb.AppendLine("| Style Clash | Edge | Detail |");
                sb.AppendLine("|:---|:---|:---|");
                foreach (var c in clashes)
                {
                    sb.AppendLine($"| **{Clean(c.Title)}** | {c.AdvantageTeam} | {Clean(c.Detail)} |");
                }
                sb.AppendLine();
            }

            var keys = data.Clash.AwayKeys.Take(2).Concat(data.Clash.HomeKeys.Take(2)).ToList();
            if (keys.Count > 0)
            {
                sb.AppendLine("**Keys to Watch:**");
                foreach (var k in keys)
                {
                    sb.AppendLine($"- **{k.TeamAbbreviation}** ({Clean(k.Title)}): {Clean(k.TargetDescription)}");
                }
                sb.AppendLine();
            }
        }

        sb.AppendLine($"Full interactive shot charts, flow river & audited ledger: [{AppIdentity.Name}]({gameUrl}) *(no ads, no betting odds)*");
        return sb.ToString();
    }

    private static string Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? "-" : text.Replace("|", "/").Replace("\n", " ").Replace("\r", " ").Trim();
}
