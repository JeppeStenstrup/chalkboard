namespace Chalkboard.Core.Nba;

public sealed record MatchupBlueprintDto(
    string Season,
    string FavoriteTeam,
    string OpponentTeam,
    bool FavoriteIsHome,
    CourtClashDto? FavoriteAttackClash,
    CourtClashDto? OpponentAttackClash,
    TeamSpatialProfileDto? FavoriteSpatial,
    TeamSpatialProfileDto? OpponentSpatial,
    MatchupQuarterWaveDto? QuarterWave,
    IReadOnlyList<PlayerInjuryRippleDto> FavoriteInjuryRipples,
    IReadOnlyList<PlayerInjuryRippleDto> OpponentInjuryRipples,
    double SpatialPredictionDelta,
    string? SpatialPredictionSummary);
