namespace Chalkboard.Data.Entities;

public sealed class NhlTeamEntity
{
    public string Abbreviation { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Conference { get; set; } = string.Empty;
    public string Division { get; set; } = string.Empty;
    public int GamesPlayed { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int OtLosses { get; set; }
    public int Points { get; set; }
    public double? PointPct { get; set; }
    public int GoalsFor { get; set; }
    public int GoalsAgainst { get; set; }
    public int GoalDiff { get; set; }
    public int L10Wins { get; set; }
    public int L10Losses { get; set; }
    public int L10OtLosses { get; set; }
    public string StreakCode { get; set; } = string.Empty;
    public int StreakCount { get; set; }
    public int ConferenceRank { get; set; }
    public int DivisionRank { get; set; }
    public int HomeWins { get; set; }
    public int HomeLosses { get; set; }
    public int HomeOtLosses { get; set; }
    public int AwayWins { get; set; }
    public int AwayLosses { get; set; }
    public int AwayOtLosses { get; set; }
    public double? ShotsForPerGame { get; set; }
    public double? ShotsAgainstPerGame { get; set; }
    public double? PowerPlayPct { get; set; }
    public double? PenaltyKillPct { get; set; }
    public double? FaceoffWinPct { get; set; }
    public string? LogoUrl { get; set; }
    public string? LogoDarkUrl { get; set; }
}

public sealed class NhlPlayerEntity
{
    public int PlayerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public int? SweaterNumber { get; set; }
    public string? ShootsCatches { get; set; }
    public int? HeightIn { get; set; }
    public int? WeightLb { get; set; }
    public string? BirthCountry { get; set; }
    public string? HeadshotUrl { get; set; }
}

public sealed class NhlGameEntity
{
    public string GameId { get; set; } = string.Empty;
    public string Season { get; set; } = string.Empty;
    public int GameType { get; set; }
    public string GameDate { get; set; } = string.Empty;
    public string? GameTimeUtc { get; set; }
    public int GameStatus { get; set; }
    public string StatusText { get; set; } = string.Empty;
    public int? HomeTeamId { get; set; }
    public string HomeTeamAbbreviation { get; set; } = string.Empty;
    public int? HomeScore { get; set; }
    public int? AwayTeamId { get; set; }
    public string AwayTeamAbbreviation { get; set; } = string.Empty;
    public int? AwayScore { get; set; }
    public string? ArenaName { get; set; }
    public string? Broadcaster { get; set; }
    public string? LastPeriodType { get; set; }
    public string? HighlightVideoUrl { get; set; }
    public string? HighlightVideoTitle { get; set; }
}

public sealed class NhlShotEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string GameId { get; set; } = string.Empty;
    public int EventId { get; set; }
    public string GameDate { get; set; } = string.Empty;
    public int Period { get; set; }
    public string TimeInPeriod { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public int? GoalieId { get; set; }
    public string? GoalieName { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string ShotType { get; set; } = string.Empty;
    public string ZoneCode { get; set; } = string.Empty;
    public string SituationCode { get; set; } = string.Empty;
    public int XCoord { get; set; }
    public int YCoord { get; set; }
    public bool IsGoal { get; set; }
}

public sealed class NhlPlayByPlayEventEntity
{
    public long Id { get; set; }
    public string GameId { get; set; } = string.Empty;
    public int EventId { get; set; }
    public int Period { get; set; }
    public string TimeInPeriod { get; set; } = string.Empty;
    public string TimeRemaining { get; set; } = string.Empty;
    public double? SecondsRemaining { get; set; }
    public string? SituationCode { get; set; }
    public int? TeamId { get; set; }
    public string? TeamAbbreviation { get; set; }
    public int? PlayerId { get; set; }
    public string? PlayerName { get; set; }
    public int? Assist1PlayerId { get; set; }
    public string? Assist1PlayerName { get; set; }
    public int? Assist2PlayerId { get; set; }
    public string? Assist2PlayerName { get; set; }
    public int? GoalieId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? ShotType { get; set; }
    public string? ZoneCode { get; set; }
    public int? XCoord { get; set; }
    public int? YCoord { get; set; }
    public int ScoreHome { get; set; }
    public int ScoreAway { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool HasGoalReplay { get; set; }
}

public sealed class NhlShiftEntity
{
    public long Id { get; set; }
    public string GameId { get; set; } = string.Empty;
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public int Period { get; set; }
    public int ShiftNumber { get; set; }
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int StartSeconds { get; set; }
    public int EndSeconds { get; set; }
    public int DurationSeconds { get; set; }
}

public sealed class NhlGoalReplayEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string GameId { get; set; } = string.Empty;
    public int EventId { get; set; }
    public int Period { get; set; }
    public string TimeInPeriod { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public int? ScorerPlayerId { get; set; }
    public string ScorerName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string HomeTeamAbbreviation { get; set; } = string.Empty;
    public string AwayTeamAbbreviation { get; set; } = string.Empty;
    public int FrameCount { get; set; }
    public string FramesJson { get; set; } = "[]";
}

public sealed class NhlSkaterSeasonStatEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string SeasonType { get; set; } = string.Empty;
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public int GamesPlayed { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public int Points { get; set; }
    public int PlusMinus { get; set; }
    public int PenaltyMinutes { get; set; }
    public int PowerPlayGoals { get; set; }
    public int ShorthandedGoals { get; set; }
    public int GameWinningGoals { get; set; }
    public int OvertimeGoals { get; set; }
    public int Shots { get; set; }
    public double? ShootingPct { get; set; }
    public double? AvgToiSeconds { get; set; }
    public double? AvgShiftsPerGame { get; set; }
    public double? FaceoffWinPct { get; set; }
    public string? HeadshotUrl { get; set; }
}

public sealed class NhlGoalieSeasonStatEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string SeasonType { get; set; } = string.Empty;
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public int GamesPlayed { get; set; }
    public int GamesStarted { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int OtLosses { get; set; }
    public double? GoalsAgainstAvg { get; set; }
    public double? SavePct { get; set; }
    public int ShotsAgainst { get; set; }
    public int Saves { get; set; }
    public int GoalsAgainst { get; set; }
    public int Shutouts { get; set; }
    public int ToiSeconds { get; set; }
    public string? HeadshotUrl { get; set; }
}

public sealed class NhlTeamGameLogEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string GameId { get; set; } = string.Empty;
    public string GameDate { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public string OpponentAbbreviation { get; set; } = string.Empty;
    public bool IsHome { get; set; }
    public int GoalsFor { get; set; }
    public int GoalsAgainst { get; set; }
    public int ShotsFor { get; set; }
    public int ShotsAgainst { get; set; }
    public int PpGoals { get; set; }
    public int PpOpportunities { get; set; }
    public int PkGoalsAgainst { get; set; }
    public int PkTimesShorthanded { get; set; }
    public double? FaceoffWinPct { get; set; }
    public bool Won { get; set; }
    public bool OtLoss { get; set; }
}

public sealed class NhlSkaterGameLogEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string GameId { get; set; } = string.Empty;
    public string GameDate { get; set; } = string.Empty;
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public string OpponentAbbreviation { get; set; } = string.Empty;
    public bool IsHome { get; set; }
    public string Position { get; set; } = string.Empty;
    public int Goals { get; set; }
    public int Assists { get; set; }
    public int Points { get; set; }
    public int PlusMinus { get; set; }
    public int PenaltyMinutes { get; set; }
    public int PowerPlayGoals { get; set; }
    public int ShorthandedGoals { get; set; }
    public int GameWinningGoals { get; set; }
    public int Shots { get; set; }
    public int ToiSeconds { get; set; }
    public int Shifts { get; set; }
    public double? FaceoffWinPct { get; set; }
    public int Hits { get; set; }
    public int BlockedShots { get; set; }
}

public sealed class NhlGoalieGameLogEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string GameId { get; set; } = string.Empty;
    public string GameDate { get; set; } = string.Empty;
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public string OpponentAbbreviation { get; set; } = string.Empty;
    public bool IsHome { get; set; }
    public string Decision { get; set; } = string.Empty;
    public int ShotsAgainst { get; set; }
    public int Saves { get; set; }
    public int GoalsAgainst { get; set; }
    public double? SavePct { get; set; }
    public bool Shutout { get; set; }
    public int ToiSeconds { get; set; }
}

public sealed class NhlPlayerInjuryEntity
{
    public string InjuryId { get; set; } = string.Empty;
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
