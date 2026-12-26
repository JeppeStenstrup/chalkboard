namespace Chalkboard.Core.Nhl;

public sealed record NhlZoneSpatialDto(
    string ZoneLabel,
    int Attempts,
    int Goals,
    double ActualPct,
    double ExpectedPct,
    double DeltaPct);

public sealed record NhlTeamSpatialProfileDto(
    string TeamAbbreviation,
    int OffAttempts,
    int OffGoals,
    double OffExpectedGoals,
    double OffActualShPct,
    double OffExpectedShPct,
    double OffFinishingDelta,
    int DefAttempts,
    int DefGoalsAllowed,
    double DefExpectedGoalsAllowed,
    IReadOnlyList<NhlZoneSpatialDto> OffenseZones,
    IReadOnlyList<NhlZoneSpatialDto> DefenseZones);

public sealed record NhlLeagueSpatialSummaryDto(
    string Season,
    int TotalShots,
    IReadOnlyDictionary<string, NhlTeamSpatialProfileDto> Teams);

public sealed record NhlZoneClashRowDto(
    string ZoneLabel,
    double OffFreqPct,
    double OffGoalPct,
    double DefGoalPctAllowed,
    double ProjectedGoalPct,
    double EdgeVsLeaguePct);

public sealed record NhlRinkClashDto(
    string AttackingTeam,
    string DefendingTeam,
    double ExpectedGoalsEdgePer100Shots,
    IReadOnlyList<NhlZoneClashRowDto> Zones);

public sealed record NhlPeriodWaveDto(
    int Period,
    string Label,
    double FavGoalDiff,
    double OppGoalDiff,
    double NetEdge);

public sealed record NhlMatchupPeriodWaveDto(
    string FavoriteTeam,
    string OpponentTeam,
    IReadOnlyList<NhlPeriodWaveDto> Periods,
    string Summary);

public sealed record NhlInjuryRippleDto(
    string PlayerName,
    string Status,
    string? InjuryType,
    bool IsGoalie,
    double? SeasonPpg,
    int GamesWithout,
    double TeamGfWithout,
    double TeamGfWith,
    string ImpactSummary);

public sealed record NhlMatchupBlueprintDto(
    string Season,
    string FavoriteTeam,
    string OpponentTeam,
    bool FavoriteIsHome,
    NhlRinkClashDto? FavoriteAttackClash,
    NhlRinkClashDto? OpponentAttackClash,
    NhlTeamSpatialProfileDto? FavoriteSpatial,
    NhlTeamSpatialProfileDto? OpponentSpatial,
    NhlMatchupPeriodWaveDto? PeriodWave,
    IReadOnlyList<NhlInjuryRippleDto> FavoriteInjuryRipples,
    IReadOnlyList<NhlInjuryRippleDto> OpponentInjuryRipples,
    string? SpatialPredictionSummary);
