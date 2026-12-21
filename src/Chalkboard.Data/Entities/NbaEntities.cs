namespace Chalkboard.Data.Entities;

public sealed class TeamEntity
{
    public int TeamId { get; set; }
    public string Abbreviation { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public int? YearFounded { get; set; }
}

public sealed class PlayerEntity
{
    public int PlayerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public int? TeamId { get; set; }
    public string? TeamAbbreviation { get; set; }
    public bool IsActive { get; set; }
    public string? FromYear { get; set; }
    public string? ToYear { get; set; }
}

public sealed class ShotEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string GameId { get; set; } = string.Empty;
    public int GameEventId { get; set; }
    public string GameDate { get; set; } = string.Empty;
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public int TeamId { get; set; }
    public int Period { get; set; }
    public int MinutesRemaining { get; set; }
    public int SecondsRemaining { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string ShotType { get; set; } = string.Empty;
    public string ShotZoneBasic { get; set; } = string.Empty;
    public string ShotZoneArea { get; set; } = string.Empty;
    public string ShotZoneRange { get; set; } = string.Empty;
    public int ShotDistance { get; set; }
    public int LocX { get; set; }
    public int LocY { get; set; }
    public bool Made { get; set; }
}

public sealed class PlayTypeStatEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string SeasonType { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public int? TeamId { get; set; }
    public string TeamAbbreviation { get; set; } = string.Empty;
    public string TeamName { get; set; } = string.Empty;
    public int? PlayerId { get; set; }
    public string? PlayerName { get; set; }
    public string PlayType { get; set; } = string.Empty;
    public string TypeGrouping { get; set; } = string.Empty;
    public int GamesPlayed { get; set; }
    public double? PossessionsPerGame { get; set; }
    public double? FrequencyPct { get; set; }
    public double? PointsPerPossession { get; set; }
    public double? FgPct { get; set; }
    public double? EfgPct { get; set; }
    public double? PointsPerGame { get; set; }
    public double? Percentile { get; set; }
}

public sealed class GameEntity
{
    public string GameId { get; set; } = string.Empty;
    public string Season { get; set; } = string.Empty;
    public string SeasonType { get; set; } = string.Empty;
    public string GameDate { get; set; } = string.Empty;
    public int? HomeTeamId { get; set; }
    public string? HomeTeamAbbreviation { get; set; }
    public int? HomeScore { get; set; }
    public int? AwayTeamId { get; set; }
    public string? AwayTeamAbbreviation { get; set; }
    public int? AwayScore { get; set; }

    public List<PlayByPlayEventEntity> Events { get; set; } = [];
}

public sealed class PlayByPlayEventEntity
{
    public long Id { get; set; }
    public string GameId { get; set; } = string.Empty;
    public int ActionNumber { get; set; }
    public int Period { get; set; }
    public string Clock { get; set; } = string.Empty;
    public double? SecondsRemaining { get; set; }
    public int? TeamId { get; set; }
    public string? TeamAbbreviation { get; set; }
    public int? PlayerId { get; set; }
    public string? PlayerName { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string? SubType { get; set; }
    public string Description { get; set; } = string.Empty;
    public int ScoreHome { get; set; }
    public int ScoreAway { get; set; }
    public int ScoreMargin { get; set; }
    public bool IsFieldGoal { get; set; }
    public string? ShotResult { get; set; }
    public int? XLegacy { get; set; }
    public int? YLegacy { get; set; }
    public bool IsClutch { get; set; }

    public GameEntity? Game { get; set; }
}
