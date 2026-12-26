namespace Chalkboard.Core.Nhl;

public sealed record NhlPbpInput(
    int EventId,
    int Period,
    string TimeInPeriod,
    string TimeRemaining,
    double? SecondsRemaining,
    string? SituationCode,
    string? TeamAbbreviation,
    int? PlayerId,
    string? PlayerName,
    int? Assist1PlayerId,
    string? Assist1PlayerName,
    int? Assist2PlayerId,
    string? Assist2PlayerName,
    int? GoalieId,
    string EventType,
    string? ShotType,
    string? ZoneCode,
    int? XCoord,
    int? YCoord,
    int ScoreHome,
    int ScoreAway,
    string Description,
    bool HasGoalReplay);

public sealed record NhlShotInput(
    string GameId,
    string TeamAbbreviation,
    string OpponentAbbreviation,
    string PlayerName,
    int PlayerId,
    string EventType,
    string ShotType,
    string SituationCode,
    int XCoord,
    int YCoord,
    bool IsGoal);

public sealed record NhlShiftInput(
    int PlayerId,
    string PlayerName,
    string TeamAbbreviation,
    int Period,
    int StartSeconds,
    int EndSeconds,
    int DurationSeconds,
    bool IsGoalie);

public sealed record NhlScoreFlowPointDto(
    double ElapsedSeconds,
    int Period,
    string ClockDisplay,
    int ScoreHome,
    int ScoreAway,
    int HomeMargin,
    bool IsClutch);

public sealed record NhlGoalRunDto(
    string TeamAbbreviation,
    bool IsHome,
    double StartElapsedSec,
    double EndElapsedSec,
    int GoalsScored,
    string Label);

public sealed record NhlScoreFlowPinDto(
    double ElapsedSeconds,
    int Period,
    string ClockDisplay,
    string? TeamAbbreviation,
    bool? IsHome,
    string PinKind,
    string Label);

public sealed record NhlScoreFlowRiverDto(
    double TotalGameSeconds,
    int MaxPeriod,
    int MaxAbsMargin,
    IReadOnlyList<NhlScoreFlowPointDto> Points,
    IReadOnlyList<NhlGoalRunDto> Runs,
    IReadOnlyList<NhlScoreFlowPinDto> Pins,
    double? ClutchStartSec,
    double? ClutchEndSec);

public sealed record NhlPlayerShiftSpanDto(
    double StartElapsedSec,
    double EndElapsedSec,
    int Period,
    int DurationSeconds,
    string StartClock,
    string EndClock);

public sealed record NhlShiftEventPinDto(
    double ElapsedSeconds,
    int Period,
    string Kind,
    string Label);

public sealed record NhlPlayerShiftRowDto(
    int PlayerId,
    string DisplayName,
    string TeamAbbreviation,
    bool IsGoalie,
    double TotalToiMinutes,
    int ShiftCount,
    double AvgShiftSeconds,
    IReadOnlyList<NhlPlayerShiftSpanDto> Shifts,
    IReadOnlyList<NhlShiftEventPinDto> EventPins);

public sealed record NhlShiftGanttDto(
    double TotalGameSeconds,
    int MaxPeriod,
    IReadOnlyList<NhlPlayerShiftRowDto> AwayRows,
    IReadOnlyList<NhlPlayerShiftRowDto> HomeRows);

public sealed record NhlZoneXgSplitDto(
    string ZoneLabel,
    int ShotsOnGoal,
    int Goals,
    double ExpectedGoals,
    double GoalsDelta);

public sealed record NhlTeamProcessLuckDto(
    string TeamAbbreviation,
    int ShotsOnGoal,
    int CorsiAttempts,
    int Goals,
    double ExpectedGoals,
    double FinishingDelta,
    double ActualShPct,
    double ExpectedShPct,
    double GoalieGsax,
    IReadOnlyList<NhlZoneXgSplitDto> ZoneSplits);

public sealed record NhlProcessLuckSummaryDto(
    NhlTeamProcessLuckDto Away,
    NhlTeamProcessLuckDto Home,
    string VerdictBadge,
    string VerdictDetail);

public sealed record NhlTeamFourPillarsDto(
    string TeamAbbreviation,
    double ShootingPct,
    double SavePct,
    double Pdo,
    double ShotSharePct,
    double SlotShotSharePct,
    int PpGoals,
    int PenaltiesTaken,
    double FaceoffPct,
    int Hits,
    int BlockedShots);

public sealed record NhlFourPillarsSummaryDto(
    NhlTeamFourPillarsDto Away,
    NhlTeamFourPillarsDto Home,
    string KeyEdgeSummary);

public sealed record NhlGoalPointDto(
    string TeamAbbreviation,
    string ScorerName,
    string? Assist1Name,
    string? Assist2Name,
    int XCoord,
    int YCoord,
    int Period,
    string TimeInPeriod,
    string ShotType,
    string StrengthLabel);

public sealed record NhlAssistDuoDto(
    string TeamAbbreviation,
    string PasserName,
    string ScorerName,
    int AssistsCount,
    int PrimaryCount,
    int SecondaryCount);

public sealed record NhlFeederSummaryDto(
    string TeamAbbreviation,
    string PlayerName,
    int TotalAssists,
    int PrimaryAssists,
    int SecondaryAssists,
    string? TopTargetsSummary);

public sealed record NhlFinisherSummaryDto(
    string TeamAbbreviation,
    string PlayerName,
    int Goals,
    int AssistedGoals,
    string? TopFeedersSummary);

public sealed record NhlAssistWebDto(
    int AwayAssistedGoals,
    int AwayTotalGoals,
    int HomeAssistedGoals,
    int HomeTotalGoals,
    IReadOnlyList<NhlAssistDuoDto> AwayDuos,
    IReadOnlyList<NhlAssistDuoDto> HomeDuos,
    IReadOnlyList<NhlFeederSummaryDto> AwayFeeders,
    IReadOnlyList<NhlFeederSummaryDto> HomeFeeders,
    IReadOnlyList<NhlFinisherSummaryDto> AwayFinishers,
    IReadOnlyList<NhlFinisherSummaryDto> HomeFinishers,
    IReadOnlyList<NhlGoalPointDto> Goals);

public sealed record NhlMiddleOutStatRow(
    string Label,
    string AwayDisplay,
    string HomeDisplay,
    double AwayBarPct,
    double HomeBarPct,
    bool AwayLeads,
    bool HomeLeads);

public sealed record NhlGameHighlightDto(
    string Badge,
    string Title,
    string Detail,
    int? EventId);

public sealed record NhlGameDnaDto(
    string GameId,
    string AwayTeam,
    string HomeTeam,
    int AwayScore,
    int HomeScore,
    NhlScoreFlowRiverDto ScoreFlow,
    NhlShiftGanttDto ShiftGantt,
    NhlProcessLuckSummaryDto ProcessLuck,
    NhlAssistWebDto AssistWeb,
    NhlFourPillarsSummaryDto FourPillars,
    IReadOnlyList<NhlMiddleOutStatRow> MiddleOutStats,
    IReadOnlyList<NhlGameHighlightDto> Highlights,
    int LeadChanges,
    int LargestAwayLead,
    int LargestHomeLead);
