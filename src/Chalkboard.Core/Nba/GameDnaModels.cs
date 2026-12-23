namespace Chalkboard.Core.Nba;

public sealed record GameDnaPbpInput(
    int ActionNumber,
    int Period,
    string Clock,
    double? SecondsRemaining,
    string? TeamAbbreviation,
    int? PlayerId,
    string? PlayerName,
    string ActionType,
    string? SubType,
    string Description,
    int ScoreHome,
    int ScoreAway,
    bool IsFieldGoal,
    string? ShotResult,
    int? XLegacy,
    int? YLegacy,
    bool IsClutch);

public sealed record ScoreFlowPointDto(
    double ElapsedSeconds,
    int Period,
    string ClockDisplay,
    int ScoreHome,
    int ScoreAway,
    int HomeMargin,
    bool IsClutch);

public sealed record ScoreFlowRunDto(
    string TeamAbbreviation,
    bool IsHome,
    double StartElapsedSec,
    double EndElapsedSec,
    int TeamPoints,
    int OpponentPoints,
    string Label);

public sealed record TimeoutPinDto(
    double ElapsedSeconds,
    int Period,
    string ClockDisplay,
    string? TeamAbbreviation,
    bool? IsHome,
    int AtoPointsScored,
    string AtoOutcomeLabel,
    bool StoppedOpponentRun);

public sealed record ChallengePinDto(
    double ElapsedSeconds,
    int Period,
    string ClockDisplay,
    bool Overturned,
    string Label);

public sealed record ScoreFlowRiverDto(
    double TotalGameSeconds,
    int MaxPeriod,
    int MaxAbsMargin,
    IReadOnlyList<ScoreFlowPointDto> Points,
    IReadOnlyList<ScoreFlowRunDto> Runs,
    IReadOnlyList<TimeoutPinDto> Timeouts,
    IReadOnlyList<ChallengePinDto> Challenges,
    double? ClutchStartSec,
    double? ClutchEndSec);

public sealed record StintFoulPinDto(
    double ElapsedSeconds,
    int Period,
    string ClockDisplay,
    int FoulNumber,
    bool IsFoulTrouble);

public sealed record PlayerStintDto(
    double StartElapsedSec,
    double EndElapsedSec,
    int Period,
    int PlusMinus,
    string StartClock,
    string EndClock,
    int TeamPts,
    int OppPts,
    int PlayerPts,
    int PlayerFgm,
    int PlayerFga,
    int PlayerFg3m,
    int PlayerFg3a,
    int PlayerAst,
    int PlayerPf);

public sealed record PlayerRotationRowDto(
    string PlayerKey,
    string DisplayName,
    string TeamAbbreviation,
    double TotalMinutes,
    int GamePlusMinus,
    bool IsCloser,
    bool IsStarter,
    int Points,
    int Fouls,
    double LongestStintMinutes,
    IReadOnlyList<PlayerStintDto> Stints,
    IReadOnlyList<StintFoulPinDto> FoulPins);

public sealed record LineupWindowDto(
    double StartElapsedSec,
    double EndElapsedSec,
    int Period);

public sealed record LineupUnitDto(
    string Label,
    IReadOnlyList<string> PlayerKeys,
    IReadOnlyList<string> PlayerNames,
    double TotalMinutes,
    int PlusMinus,
    int TeamPts,
    int OppPts,
    IReadOnlyList<LineupWindowDto> Windows);

public sealed record TeamRotationSummaryDto(
    int StartersPts,
    int BenchPts,
    int StartersPlusMinus,
    int BenchPlusMinus,
    string? GasTankPlayer,
    double GasTankMinutes,
    IReadOnlyList<LineupUnitDto> KeyUnits);

public sealed record RotationGanttDto(
    double TotalGameSeconds,
    int MaxPeriod,
    IReadOnlyList<PlayerRotationRowDto> AwayRows,
    IReadOnlyList<PlayerRotationRowDto> HomeRows,
    TeamRotationSummaryDto AwaySummary,
    TeamRotationSummaryDto HomeSummary);

public sealed record TeamFourFactorsDto(
    string TeamAbbreviation,
    double EfgPct,
    double TovPct,
    double OrebPct,
    double Ftr,
    int PaintPts,
    int SecondChancePts,
    int FastBreakPts,
    int PointsOffTurnovers);

public sealed record FourFactorsSummaryDto(
    TeamFourFactorsDto Away,
    TeamFourFactorsDto Home,
    string KeyEdgeSummary);

public sealed record ZoneProcessSplitDto(
    string Label,
    int Made,
    int Attempts,
    int ActualPts,
    double ExpectedPts,
    double PtsDelta);

public sealed record TeamProcessLuckDto(
    string TeamAbbreviation,
    int Fga,
    int Fgm,
    int Fg3m,
    int ActualFgPts,
    double ExpectedFgPts,
    double ShotMakingPtsDelta,
    double ActualEfgPct,
    double ExpectedEfgPct,
    double EfgDelta,
    int FreeThrowPts,
    int TotalPts,
    IReadOnlyList<ZoneProcessSplitDto> ZoneSplits);

public sealed record ProcessLuckSummaryDto(
    TeamProcessLuckDto Away,
    TeamProcessLuckDto Home,
    string VerdictBadge,
    string VerdictDetail);

public sealed record AssistedShotPointDto(
    string TeamAbbreviation,
    string PasserName,
    string ScorerName,
    int LocX,
    int LocY,
    bool IsThree,
    int Period,
    string ClockDisplay,
    string ZoneLabel,
    int Points,
    string CreationType = "Other",
    bool IsClutch = false);

public sealed record AssistDuoDto(
    string TeamAbbreviation,
    string PasserName,
    string ScorerName,
    int Count,
    int ThreePtCount,
    int RimCount,
    int MidPaintCount,
    int PointsCreated,
    double AvgX,
    double AvgY,
    int ReciprocalCount = 0);

public sealed record PasserSummaryDto(
    string TeamAbbreviation,
    string PasserName,
    int TotalAssists,
    int PointsCreated,
    int ThreePtAssists,
    int RimAssists,
    double? PotentialAstPerGame = null,
    double? SecondaryAstPerGame = null,
    double? PassesMadePerGame = null,
    double? AstToPassPct = null,
    string? TopTargetsSummary = null);

public sealed record ReceiverSummaryDto(
    string TeamAbbreviation,
    string ScorerName,
    int AssistedMakes,
    int AssistedPoints,
    int ThreePtMakes,
    int RimMakes,
    string? TopFeedersSummary = null);

public sealed record AssistWebDto(
    int AwayAssistedMakes,
    int AwayTotalMakes,
    int HomeAssistedMakes,
    int HomeTotalMakes,
    int AwayAssistedPts,
    int HomeAssistedPts,
    IReadOnlyList<AssistDuoDto> AwayDuos,
    IReadOnlyList<AssistDuoDto> HomeDuos,
    IReadOnlyList<PasserSummaryDto> AwayPassers,
    IReadOnlyList<PasserSummaryDto> HomePassers,
    IReadOnlyList<ReceiverSummaryDto> AwayReceivers,
    IReadOnlyList<ReceiverSummaryDto> HomeReceivers,
    IReadOnlyList<AssistedShotPointDto> Shots);

public sealed record GameDnaDto(
    string GameId,
    string AwayTeam,
    string HomeTeam,
    int AwayScore,
    int HomeScore,
    ScoreFlowRiverDto ScoreFlow,
    RotationGanttDto Rotations,
    ProcessLuckSummaryDto ProcessLuck,
    AssistWebDto AssistWeb,
    FourFactorsSummaryDto FourFactors);
