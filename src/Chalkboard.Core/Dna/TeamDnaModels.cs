using Chalkboard.Core.Common;

namespace Chalkboard.Core.Dna;

public sealed record TeamDnaAxisDto(
    string Key,
    string Label,
    string Category,
    double? BaselineValue,
    double? ActiveValue,
    string Unit,
    int? LeagueRank,
    int LeagueSize,
    double Percentile,
    bool HigherIsBetter,
    string? AdjustmentNote = null)
{
    public bool HasData => BaselineValue.HasValue && ActiveValue.HasValue;
    public bool IsAdjusted => HasData && Math.Abs(ActiveValue!.Value - BaselineValue!.Value) >= 0.05;
    public string FormattedBaseline => BaselineValue.HasValue ? FormatVal(BaselineValue.Value, Unit) : "—";
    public string FormattedActive => ActiveValue.HasValue ? FormatVal(ActiveValue.Value, Unit) : "—";

    private static string FormatVal(double v, string unit) => unit switch
    {
        "%" => $"{v:0.0}%",
        "sv%" => $"{v:.000}",
        "pts" => $"{v:0.0}",
        "g" => $"{v:0.00}",
        _ => $"{v:0.0}"
    };
}

public sealed record TeamArchetypeBadgeDto(
    string Label,
    string Category,
    string Tone,
    string BackingStatSummary);

public sealed record TeamDnaProfileDto(
    SportKind Sport,
    string Season,
    string TeamAbbreviation,
    string TeamFullName,
    string SnapshotDate,
    IReadOnlyList<TeamArchetypeBadgeDto> Archetypes,
    IReadOnlyList<TeamDnaAxisDto> Axes,
    double VolatilityScore,
    string VolatilityLabel,
    string SummaryTagline,
    bool HasActiveAdjustments,
    IReadOnlyList<string> ActiveAdjustmentNotes);

public sealed record StyleClashItemDto(
    string Key,
    string Title,
    string Category,
    string AdvantageTeam,
    double ImpactScore,
    string Severity,
    string Detail,
    string AwayStatBacking,
    string HomeStatBacking);

public sealed record GameKeyConditionDto(
    string KeyId,
    string TeamAbbreviation,
    string Title,
    string TargetDescription,
    string MetricKey,
    double TargetThreshold,
    bool GreaterOrEqual,
    string BackingContext);

public sealed record GradedKeyConditionDto(
    GameKeyConditionDto Key,
    double? ActualValue,
    string ActualDisplay,
    string Verdict,
    string Summary);

public sealed record UnifiedPredictionFactorDto(
    string Name,
    double HomeDelta,
    string Summary);

public sealed record UnifiedMatchupPredictionDto(
    double HomeWinProbabilityPct,
    double AwayWinProbabilityPct,
    double ProjectedHomeMargin,
    string MarginUnit,
    string ConfidenceLabel,
    string FavoredTeamAbbreviation,
    double VolatilityScore,
    string VolatilityLabel,
    string VolatilityReason,
    double MacroHomeMargin,
    double DnaClashHomeDelta,
    IReadOnlyList<UnifiedPredictionFactorDto> Factors);

public sealed record MatchupDnaClashDto(
    TeamDnaProfileDto AwayDna,
    TeamDnaProfileDto HomeDna,
    UnifiedMatchupPredictionDto Prediction,
    IReadOnlyList<StyleClashItemDto> LookOutForAlerts,
    IReadOnlyList<StyleClashItemDto> AllClashes,
    IReadOnlyList<GameKeyConditionDto> AwayKeys,
    IReadOnlyList<GameKeyConditionDto> HomeKeys);

public sealed record TeamDnaAxisComparisonDto(
    string Label,
    string AwayExpected,
    string AwayActual,
    string HomeExpected,
    string HomeActual,
    string WinnerNote);

public sealed record SeasonModelAccuracyDto(
    string Season,
    int GradedCount,
    int CorrectCount,
    int UpsetCount,
    double AccuracyPct,
    int TotalCompletedSeasonGames = 0,
    string? TrackingSinceDate = null,
    bool IsPartialCurrentSeason = false);

public sealed record PostGameAutopsyDto(
    string GameId,
    SportKind Sport,
    string GameDate,
    string AwayTeam,
    string HomeTeam,
    int AwayScore,
    int HomeScore,
    bool HadPreGameSnapshot,
    DateTime? SnapshotCapturedUtc,
    UnifiedMatchupPredictionDto PreGamePrediction,
    bool PredictionCorrect,
    bool WasUpset,
    string OutcomeHeadline,
    string WhyItHappenedSummary,
    double? StyleProcessEdgeHome,
    double? ShootingLuckEdgeHome,
    IReadOnlyList<GradedKeyConditionDto> GradedKeys,
    IReadOnlyList<TeamDnaAxisComparisonDto> ExpectedVsActualStats);

public sealed record TeamDnaInputInjury(
    string PlayerName,
    string Status,
    double MissProbability,
    double ImpactPoints,
    double? PtsPerGame,
    double? Fg3aPerGame,
    double? BlkPerGame,
    double? AstPerGame,
    double? RebPerGame,
    bool IsGoalie = false);

public sealed record NbaTeamDnaRawInput(
    string TeamAbbreviation,
    string TeamFullName,
    int GamesPlayed,
    int Wins,
    int Losses,
    double OffRating,
    double DefRating,
    double NetRating,
    double Pace,
    double EfgPct,
    double Fg3aRatePct,
    double Fg3Pct,
    double FtRatePct,
    double OrebPct,
    double DrebPct,
    double TovPct,
    double AstPct,
    double OppEfgPct,
    double OppFg3aRatePct,
    double OppFg3Pct,
    double OppFtRatePct,
    double OppTovPerGame,
    double? OffRimFreqPct,
    double? OffRimFgPct,
    double? OppRimFreqPct,
    double? OppRimFgPct,
    double Last10PointDiff,
    int Last10Wins,
    int Last10Losses,
    double MarginStdDev,
    int? RestDays,
    bool IsBackToBack,
    IReadOnlyList<TeamDnaInputInjury> Injuries);

public sealed record NhlTeamDnaRawInput(
    string TeamAbbreviation,
    string TeamFullName,
    int GamesPlayed,
    int Wins,
    int Losses,
    int OtLosses,
    double GoalsForPerGame,
    double GoalsAgainstPerGame,
    double ShotsForPerGame,
    double ShotsAgainstPerGame,
    double SlotShotSharePct,
    double OppSlotShotSharePct,
    double TeamSavePct,
    double PowerPlayGoalsPerGame,
    double Last10GoalDiff,
    int Last10Wins,
    int Last10Losses,
    double MarginStdDev,
    int? RestDays,
    bool IsBackToBack,
    IReadOnlyList<TeamDnaInputInjury> Injuries,
    double? ShootingPct = null,
    double? PowerPlayPct = null,
    double? PenaltyKillPct = null,
    double? FaceoffWinPct = null,
    bool HasRealSlotData = false);

public sealed record PostGameActualMetrics(
    int AwayScore,
    int HomeScore,
    double? AwayFg3Pct = null,
    double? HomeFg3Pct = null,
    double? AwayFg3aRatePct = null,
    double? HomeFg3aRatePct = null,
    double? AwayEfgPct = null,
    double? HomeEfgPct = null,
    double? AwayOreb = null,
    double? HomeOreb = null,
    double? AwayTov = null,
    double? HomeTov = null,
    double? AwayFtRatePct = null,
    double? HomeFtRatePct = null,
    double? AwayShots = null,
    double? HomeShots = null,
    double? AwaySavePct = null,
    double? HomeSavePct = null,
    double? AwaySlotShots = null,
    double? HomeSlotShots = null,
    double? StyleProcessEdgeHome = null,
    double? ShootingLuckEdgeHome = null);
