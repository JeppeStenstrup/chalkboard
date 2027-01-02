namespace Chalkboard.Core.Dna;

public sealed record NotableMomentDto(
    long Id,
    string MomentKey,
    string Sport,
    string Season,
    string GameId,
    string GameDate,
    string Category,
    string Severity,
    string TeamAbbreviation,
    string OpponentAbbreviation,
    string? PlayerName,
    string Title,
    string Detail,
    string MetricBadge,
    DateTime DetectedUtc);

public sealed record CalibrationBucketDto(
    string Label,
    double MinPct,
    double MaxPct,
    int Games,
    double AvgPredictedPct,
    double ActualWinPct,
    double CalibrationErrorPct);

public sealed record CalibrationTrendPointDto(
    string PeriodLabel,
    int Games,
    double AccuracyPct,
    double BrierScore);

public sealed record ModelCalibrationReportDto(
    string Sport,
    string Season,
    int TotalGraded,
    int CorrectCount,
    double AccuracyPct,
    double BrierScore,
    double LogLoss,
    double HomePickAccuracyPct,
    double AwayPickAccuracyPct,
    double HomePredictedRatePct,
    double HomeActualWinRatePct,
    double UpsetRatePct,
    IReadOnlyList<CalibrationBucketDto> Buckets,
    IReadOnlyList<CalibrationTrendPointDto> Trend,
    DateTime ComputedUtc)
{
    public string BrierGradeLabel => BrierScore switch
    {
        < 0.210 => "Sharp",
        < 0.235 => "Solid",
        _ => "Calibrating"
    };

    public double HomeBiasPct => Math.Round(HomePredictedRatePct - HomeActualWinRatePct, 1);
}

public sealed record LiveGameStateDto(
    string GameKey,
    string Sport,
    string GameId,
    string GameDate,
    string AwayTeamAbbreviation,
    string HomeTeamAbbreviation,
    int? AwayScore,
    int? HomeScore,
    int GameStatus,
    string StatusText,
    int? Period,
    string? Clock,
    bool IsClutch,
    string? ClutchLabel,
    DateTime UpdatedUtc);
