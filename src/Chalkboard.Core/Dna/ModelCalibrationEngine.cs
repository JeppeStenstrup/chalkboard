using System.Globalization;

namespace Chalkboard.Core.Dna;

public sealed record GradedPredictionSample(
    string GameDate,
    double HomeWinProbPct,
    double AwayWinProbPct,
    int ActualHomeScore,
    int ActualAwayScore,
    bool PredictionCorrect,
    bool WasUpset);

public static class ModelCalibrationEngine
{
    private static readonly (string Label, double MinPct, double MaxPct)[] BucketDefs =
    [
        ("50–55%", 50.0, 55.0),
        ("55–62%", 55.0, 62.0),
        ("62–70%", 62.0, 70.0),
        ("70–80%", 70.0, 80.0),
        ("80%+", 80.0, 100.1)
    ];

    public static ModelCalibrationReportDto Compute(
        string sport,
        string season,
        IReadOnlyList<GradedPredictionSample> samples,
        DateTime computedUtc)
    {
        if (samples.Count == 0)
        {
            return new ModelCalibrationReportDto(
                Sport: sport,
                Season: season,
                TotalGraded: 0,
                CorrectCount: 0,
                AccuracyPct: 0,
                BrierScore: 0,
                LogLoss: 0,
                HomePickAccuracyPct: 0,
                AwayPickAccuracyPct: 0,
                HomePredictedRatePct: 0,
                HomeActualWinRatePct: 0,
                UpsetRatePct: 0,
                Buckets: [],
                Trend: [],
                ComputedUtc: computedUtc);
        }

        var n = samples.Count;
        var correct = 0;
        var upsets = 0;
        var brierSum = 0.0;
        var logLossSum = 0.0;

        var homePicks = 0;
        var homePicksCorrect = 0;
        var awayPicks = 0;
        var awayPicksCorrect = 0;
        var homePredProbSum = 0.0;
        var homeActualWins = 0;

        var bucketItems = BucketDefs.Select(_ => new List<(double FavProbPct, bool FavWon)>()).ToArray();
        var weeklyGroups = new Dictionary<string, List<(double Brier, bool Correct)>>(StringComparer.Ordinal);

        foreach (var s in samples)
        {
            if (s.PredictionCorrect) correct++;
            if (s.WasUpset) upsets++;

            var pHome = Math.Clamp(s.HomeWinProbPct / 100.0, 0.01, 0.99);
            var homeWon = s.ActualHomeScore > s.ActualAwayScore;
            var yHome = homeWon ? 1.0 : 0.0;

            var brier = (pHome - yHome) * (pHome - yHome);
            var logLoss = -(yHome * Math.Log(pHome) + (1.0 - yHome) * Math.Log(1.0 - pHome));

            brierSum += brier;
            logLossSum += logLoss;

            homePredProbSum += s.HomeWinProbPct;
            if (homeWon) homeActualWins++;

            var pickedHome = s.HomeWinProbPct >= s.AwayWinProbPct;
            if (pickedHome)
            {
                homePicks++;
                if (homeWon) homePicksCorrect++;
            }
            else
            {
                awayPicks++;
                if (!homeWon) awayPicksCorrect++;
            }

            var favProbPct = Math.Clamp(Math.Max(s.HomeWinProbPct, s.AwayWinProbPct), 50.0, 100.0);
            var favWon = pickedHome ? homeWon : !homeWon;
            for (var b = 0; b < BucketDefs.Length; b++)
            {
                if (favProbPct >= BucketDefs[b].MinPct && favProbPct < BucketDefs[b].MaxPct)
                {
                    bucketItems[b].Add((favProbPct, favWon));
                    break;
                }
            }

            var weekKey = ResolveWeekStartKey(s.GameDate);
            if (!weeklyGroups.TryGetValue(weekKey, out var wk))
            {
                wk = [];
                weeklyGroups[weekKey] = wk;
            }
            wk.Add((brier, s.PredictionCorrect));
        }

        var buckets = new List<CalibrationBucketDto>(BucketDefs.Length);
        for (var b = 0; b < BucketDefs.Length; b++)
        {
            var items = bucketItems[b];
            var avgPred = items.Count > 0 ? Math.Round(items.Average(x => x.FavProbPct), 1) : Math.Round((BucketDefs[b].MinPct + Math.Min(100.0, BucketDefs[b].MaxPct)) * 0.5, 1);
            var actualWin = items.Count > 0 ? Math.Round(items.Count(x => x.FavWon) * 100.0 / items.Count, 1) : 0.0;
            var err = items.Count > 0 ? Math.Round(actualWin - avgPred, 1) : 0.0;

            buckets.Add(new CalibrationBucketDto(
                Label: BucketDefs[b].Label,
                MinPct: BucketDefs[b].MinPct,
                MaxPct: Math.Min(100.0, BucketDefs[b].MaxPct),
                Games: items.Count,
                AvgPredictedPct: avgPred,
                ActualWinPct: actualWin,
                CalibrationErrorPct: err));
        }

        var trend = weeklyGroups
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .TakeLast(12)
            .Select(kv => new CalibrationTrendPointDto(
                PeriodLabel: kv.Key,
                Games: kv.Value.Count,
                AccuracyPct: Math.Round(kv.Value.Count(x => x.Correct) * 100.0 / kv.Value.Count, 1),
                BrierScore: Math.Round(kv.Value.Average(x => x.Brier), 3)))
            .ToList();

        return new ModelCalibrationReportDto(
            Sport: sport,
            Season: season,
            TotalGraded: n,
            CorrectCount: correct,
            AccuracyPct: Math.Round(correct * 100.0 / n, 1),
            BrierScore: Math.Round(brierSum / n, 3),
            LogLoss: Math.Round(logLossSum / n, 3),
            HomePickAccuracyPct: homePicks > 0 ? Math.Round(homePicksCorrect * 100.0 / homePicks, 1) : 0.0,
            AwayPickAccuracyPct: awayPicks > 0 ? Math.Round(awayPicksCorrect * 100.0 / awayPicks, 1) : 0.0,
            HomePredictedRatePct: Math.Round(homePredProbSum / n, 1),
            HomeActualWinRatePct: Math.Round(homeActualWins * 100.0 / n, 1),
            UpsetRatePct: Math.Round(upsets * 100.0 / n, 1),
            Buckets: buckets,
            Trend: trend,
            ComputedUtc: computedUtc);
    }

    private static string ResolveWeekStartKey(string gameDate)
    {
        if (DateOnly.TryParseExact(gameDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        {
            var offset = ((int)d.DayOfWeek + 6) % 7; // Monday = 0
            return d.AddDays(-offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        return gameDate.Length >= 10 ? gameDate[..10] : gameDate;
    }
}
