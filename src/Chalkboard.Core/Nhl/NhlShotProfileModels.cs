namespace Chalkboard.Core.Nhl;

public sealed record NhlShotProfileEntityOption(
    string Key,
    string EntityType,
    string DisplayName,
    string TeamAbbreviation,
    int? PlayerId);

public sealed record NhlStrengthSplitDto(
    string StrengthCode,
    string Label,
    int Attempts,
    int ShotsOnGoal,
    int Goals,
    double ExpectedGoals,
    double FrequencyPct,
    double ShootingPct,
    double ExpectedShPct);

public sealed record NhlShotTypeSplitDto(
    string ShotType,
    int Attempts,
    int ShotsOnGoal,
    int Goals,
    double ExpectedGoals,
    double FrequencyPct,
    double ShootingPct);

public sealed record NhlShotProfileBreakdownDto(
    string Season,
    string DisplayName,
    int TotalAttempts,
    int TotalGoals,
    double TotalExpectedGoals,
    IReadOnlyList<NhlStrengthSplitDto> StrengthSplits,
    IReadOnlyList<NhlShotTypeSplitDto> ShotTypeSplits,
    IReadOnlyList<NhlZoneSpatialDto> ZoneSplits);
