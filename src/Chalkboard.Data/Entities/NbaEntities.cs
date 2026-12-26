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
    public string? LogoUrl { get; set; }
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
    public string? HighlightVideoUrl { get; set; }
    public string? HighlightVideoTitle { get; set; }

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

public sealed class PlayerSeasonStatEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string SeasonType { get; set; } = string.Empty;
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public int? TeamId { get; set; }
    public string TeamAbbreviation { get; set; } = string.Empty;
    public double? Age { get; set; }
    public int GamesPlayed { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public double? WinPct { get; set; }
    public double MinutesPerGame { get; set; }
    public double Fgm { get; set; }
    public double Fga { get; set; }
    public double? FgPct { get; set; }
    public double Fg3m { get; set; }
    public double Fg3a { get; set; }
    public double? Fg3Pct { get; set; }
    public double Ftm { get; set; }
    public double Fta { get; set; }
    public double? FtPct { get; set; }
    public double Oreb { get; set; }
    public double Dreb { get; set; }
    public double Reb { get; set; }
    public double Ast { get; set; }
    public double Tov { get; set; }
    public double Stl { get; set; }
    public double Blk { get; set; }
    public double Pf { get; set; }
    public double Pts { get; set; }
    public double PlusMinus { get; set; }
    public int DoubleDoubles { get; set; }
    public int TripleDoubles { get; set; }

    // Advanced
    public double? OffRating { get; set; }
    public double? DefRating { get; set; }
    public double? NetRating { get; set; }
    public double? AstPct { get; set; }
    public double? AstToRatio { get; set; }
    public double? RebPct { get; set; }
    public double? EfgPct { get; set; }
    public double? TsPct { get; set; }
    public double? UsgPct { get; set; }
    public double? Pace { get; set; }
    public double? Pie { get; set; }

    // Clutch
    public int? ClutchGp { get; set; }
    public double? ClutchMin { get; set; }
    public double? ClutchPts { get; set; }
    public double? ClutchFgPct { get; set; }
    public double? ClutchFg3Pct { get; set; }
    public double? ClutchPlusMinus { get; set; }

    // Bio / Draft
    public string? Height { get; set; }
    public string? Weight { get; set; }
    public string? College { get; set; }
    public string? Country { get; set; }
    public string? DraftYear { get; set; }
    public string? DraftRound { get; set; }
    public string? DraftNumber { get; set; }
}

public sealed class PlayerGameLogEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string SeasonType { get; set; } = string.Empty;
    public string GameId { get; set; } = string.Empty;
    public string GameDate { get; set; } = string.Empty;
    public string Matchup { get; set; } = string.Empty;
    public string? WinLoss { get; set; }
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public int? TeamId { get; set; }
    public string TeamAbbreviation { get; set; } = string.Empty;
    public double Minutes { get; set; }
    public int Fgm { get; set; }
    public int Fga { get; set; }
    public int Fg3m { get; set; }
    public int Fg3a { get; set; }
    public int Ftm { get; set; }
    public int Fta { get; set; }
    public int Oreb { get; set; }
    public int Dreb { get; set; }
    public int Reb { get; set; }
    public int Ast { get; set; }
    public int Tov { get; set; }
    public int Stl { get; set; }
    public int Blk { get; set; }
    public int Pf { get; set; }
    public int Pts { get; set; }
    public int PlusMinus { get; set; }
}

public sealed class ScheduledGameEntity
{
    public string GameId { get; set; } = string.Empty;
    public string Season { get; set; } = string.Empty;
    public string GameDate { get; set; } = string.Empty;
    public string? GameTimeUtc { get; set; }
    public int GameStatus { get; set; }
    public string StatusText { get; set; } = string.Empty;
    public int? HomeTeamId { get; set; }
    public string HomeTeamAbbreviation { get; set; } = string.Empty;
    public int? AwayTeamId { get; set; }
    public string AwayTeamAbbreviation { get; set; } = string.Empty;
    public string? ArenaName { get; set; }
    public string? ArenaCity { get; set; }
    public string? Broadcaster { get; set; }
}

public sealed class PlayerInjuryEntity
{
    public long Id { get; set; }
    public string InjuryId { get; set; } = string.Empty;
    public string Season { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public string TeamName { get; set; } = string.Empty;
    public string PlayerName { get; set; } = string.Empty;
    public string? Position { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? InjuryType { get; set; }
    public string? ReturnDate { get; set; }
    public string? ShortComment { get; set; }
    public string? UpdatedUtc { get; set; }
    public DateTime IngestedUtc { get; set; }
}

public sealed class PlayerPassingStatEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string SeasonType { get; set; } = string.Empty;
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public int? TeamId { get; set; }
    public string TeamAbbreviation { get; set; } = string.Empty;
    public int GamesPlayed { get; set; }
    public double? PassesMade { get; set; }
    public double? PassesReceived { get; set; }
    public double? Ast { get; set; }
    public double? SecondaryAst { get; set; }
    public double? PotentialAst { get; set; }
    public double? AstPointsCreated { get; set; }
    public double? AstAdj { get; set; }
    public double? AstToPassPct { get; set; }
    public double? AstToPassPctAdj { get; set; }
}
