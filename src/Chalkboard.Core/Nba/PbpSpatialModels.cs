namespace Chalkboard.Core.Nba;

public static class CourtZoneId
{
    public const string Rim = "Rim";
    public const string Paint = "Paint";
    public const string LeftMid = "LeftMid";
    public const string RightMid = "RightMid";
    public const string LeftCorner3 = "LeftCorner3";
    public const string RightCorner3 = "RightCorner3";
    public const string AboveBreak3 = "AboveBreak3";

    public static readonly IReadOnlyList<(string Id, string Label, int PointValue)> All =
    [
        (Rim, "Rim (≤5 ft)", 2),
        (Paint, "Paint / Floater", 2),
        (LeftMid, "Left Mid-Range", 2),
        (RightMid, "Right Mid-Range", 2),
        (LeftCorner3, "Left Corner 3", 3),
        (RightCorner3, "Right Corner 3", 3),
        (AboveBreak3, "Above-Break 3", 3)
    ];
}

public sealed record PbpShotInput(
    string GameId,
    string ShootingTeam,
    string DefendingTeam,
    int XLegacy,
    int YLegacy,
    string Description,
    bool Made,
    string? ActionType = null);

public sealed record LeagueZoneBaselineDto(
    string ZoneId,
    string Label,
    int PointValue,
    int Attempts,
    int Made,
    double FgPct,
    double FreqPct);

public sealed record TeamZoneStatDto(
    string ZoneId,
    string Label,
    int PointValue,
    int OffAttempts,
    int OffMade,
    double OffFgPct,
    double OffFreqPct,
    double OffFgVsLeague,
    int OffFgRank,
    int DefAttempts,
    int DefMade,
    double DefFgPctAllowed,
    double DefFreqAllowed,
    double DefFgVsLeague,
    int DefFgRank);

public sealed record TeamSpatialProfileDto(
    string TeamAbbreviation,
    int OffTotalFga,
    double OffActualEfgPct,
    double OffExpectedEfgPct,
    double OffShotMakingDelta,
    int DefTotalFga,
    double DefActualEfgAllowed,
    double DefExpectedEfgAllowed,
    double DefLuckDelta,
    IReadOnlyDictionary<string, TeamZoneStatDto> Zones);

public sealed record LeagueSpatialSummaryDto(
    string Season,
    int TotalShots,
    IReadOnlyDictionary<string, LeagueZoneBaselineDto> Baselines,
    IReadOnlyDictionary<string, TeamSpatialProfileDto> Teams);

public sealed record ZoneClashDto(
    string ZoneId,
    string Label,
    int PointValue,
    double AttackFreqPct,
    double AttackFgPct,
    double AttackFgVsLeague,
    int AttackRank,
    double DefenseFgPctAllowed,
    double DefenseFgVsLeague,
    int DefenseRank,
    double ProjectedFgPct,
    double EdgeVsLeaguePct,
    double WeightedImpactPtsPer100,
    string Tier,
    string Summary);

public sealed record CourtClashDto(
    string AttackingTeam,
    string DefendingTeam,
    double NetEdgePtsPer100,
    IReadOnlyList<ZoneClashDto> Zones,
    ZoneClashDto? BiggestEdge,
    ZoneClashDto? BiggestWall,
    string Headline);
