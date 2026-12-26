using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chalkboard.Data.Ingestion;

internal sealed record NhlTeamsFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("teams")] List<NhlTeamRecord> Teams);

internal sealed record NhlTeamRecord(
    [property: JsonPropertyName("abbreviation")] string Abbreviation,
    [property: JsonPropertyName("full_name")] string FullName,
    [property: JsonPropertyName("nickname")] string Nickname,
    [property: JsonPropertyName("city")] string City,
    [property: JsonPropertyName("conference")] string Conference,
    [property: JsonPropertyName("division")] string Division,
    [property: JsonPropertyName("games_played")] int GamesPlayed,
    [property: JsonPropertyName("wins")] int Wins,
    [property: JsonPropertyName("losses")] int Losses,
    [property: JsonPropertyName("ot_losses")] int OtLosses,
    [property: JsonPropertyName("points")] int Points,
    [property: JsonPropertyName("point_pct")] double? PointPct,
    [property: JsonPropertyName("goals_for")] int GoalsFor,
    [property: JsonPropertyName("goals_against")] int GoalsAgainst,
    [property: JsonPropertyName("goal_diff")] int GoalDiff,
    [property: JsonPropertyName("l10_wins")] int L10Wins,
    [property: JsonPropertyName("l10_losses")] int L10Losses,
    [property: JsonPropertyName("l10_ot_losses")] int L10OtLosses,
    [property: JsonPropertyName("streak_code")] string StreakCode,
    [property: JsonPropertyName("streak_count")] int StreakCount,
    [property: JsonPropertyName("conference_rank")] int ConferenceRank,
    [property: JsonPropertyName("division_rank")] int DivisionRank,
    [property: JsonPropertyName("home_wins")] int? HomeWins = null,
    [property: JsonPropertyName("home_losses")] int? HomeLosses = null,
    [property: JsonPropertyName("home_ot_losses")] int? HomeOtLosses = null,
    [property: JsonPropertyName("away_wins")] int? AwayWins = null,
    [property: JsonPropertyName("away_losses")] int? AwayLosses = null,
    [property: JsonPropertyName("away_ot_losses")] int? AwayOtLosses = null,
    [property: JsonPropertyName("logo_url")] string? LogoUrl = null,
    [property: JsonPropertyName("logo_dark_url")] string? LogoDarkUrl = null);

internal sealed record NhlPlayersFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("players")] List<NhlPlayerRecord> Players);

internal sealed record NhlPlayerRecord(
    [property: JsonPropertyName("player_id")] int PlayerId,
    [property: JsonPropertyName("full_name")] string FullName,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("position")] string Position,
    [property: JsonPropertyName("sweater_number")] int? SweaterNumber,
    [property: JsonPropertyName("shoots_catches")] string? ShootsCatches,
    [property: JsonPropertyName("height_in")] int? HeightIn,
    [property: JsonPropertyName("weight_lb")] int? WeightLb,
    [property: JsonPropertyName("birth_country")] string? BirthCountry,
    [property: JsonPropertyName("headshot_url")] string? HeadshotUrl);

internal sealed record NhlScheduleFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("games")] List<NhlGameRecord> Games);

internal sealed record NhlGameRecord(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("game_type")] int GameType,
    [property: JsonPropertyName("game_date")] string GameDate,
    [property: JsonPropertyName("game_time_utc")] string? GameTimeUtc,
    [property: JsonPropertyName("game_status")] int GameStatus,
    [property: JsonPropertyName("status_text")] string StatusText,
    [property: JsonPropertyName("home_team_id")] int? HomeTeamId,
    [property: JsonPropertyName("home_team_abbreviation")] string HomeTeamAbbreviation,
    [property: JsonPropertyName("home_score")] int? HomeScore,
    [property: JsonPropertyName("away_team_id")] int? AwayTeamId,
    [property: JsonPropertyName("away_team_abbreviation")] string AwayTeamAbbreviation,
    [property: JsonPropertyName("away_score")] int? AwayScore,
    [property: JsonPropertyName("arena_name")] string? ArenaName,
    [property: JsonPropertyName("broadcaster")] string? Broadcaster,
    [property: JsonPropertyName("last_period_type")] string? LastPeriodType);

internal sealed record NhlSkatersFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("season_type")] string SeasonType,
    [property: JsonPropertyName("skaters")] List<NhlSkaterRecord> Skaters);

internal sealed record NhlSkaterRecord(
    [property: JsonPropertyName("player_id")] int PlayerId,
    [property: JsonPropertyName("player_name")] string PlayerName,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("position")] string Position,
    [property: JsonPropertyName("games_played")] int GamesPlayed,
    [property: JsonPropertyName("goals")] int Goals,
    [property: JsonPropertyName("assists")] int Assists,
    [property: JsonPropertyName("points")] int Points,
    [property: JsonPropertyName("plus_minus")] int PlusMinus,
    [property: JsonPropertyName("penalty_minutes")] int PenaltyMinutes,
    [property: JsonPropertyName("power_play_goals")] int PowerPlayGoals,
    [property: JsonPropertyName("shorthanded_goals")] int ShorthandedGoals,
    [property: JsonPropertyName("game_winning_goals")] int GameWinningGoals,
    [property: JsonPropertyName("overtime_goals")] int OvertimeGoals,
    [property: JsonPropertyName("shots")] int Shots,
    [property: JsonPropertyName("shooting_pct")] double? ShootingPct,
    [property: JsonPropertyName("avg_toi_seconds")] double? AvgToiSeconds,
    [property: JsonPropertyName("avg_shifts_per_game")] double? AvgShiftsPerGame,
    [property: JsonPropertyName("faceoff_win_pct")] double? FaceoffWinPct,
    [property: JsonPropertyName("headshot_url")] string? HeadshotUrl);

internal sealed record NhlGoaliesFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("season_type")] string SeasonType,
    [property: JsonPropertyName("goalies")] List<NhlGoalieRecord> Goalies);

internal sealed record NhlGoalieRecord(
    [property: JsonPropertyName("player_id")] int PlayerId,
    [property: JsonPropertyName("player_name")] string PlayerName,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("games_played")] int GamesPlayed,
    [property: JsonPropertyName("games_started")] int GamesStarted,
    [property: JsonPropertyName("wins")] int Wins,
    [property: JsonPropertyName("losses")] int Losses,
    [property: JsonPropertyName("ot_losses")] int OtLosses,
    [property: JsonPropertyName("goals_against_avg")] double? GoalsAgainstAvg,
    [property: JsonPropertyName("save_pct")] double? SavePct,
    [property: JsonPropertyName("shots_against")] int ShotsAgainst,
    [property: JsonPropertyName("saves")] int Saves,
    [property: JsonPropertyName("goals_against")] int GoalsAgainst,
    [property: JsonPropertyName("shutouts")] int Shutouts,
    [property: JsonPropertyName("toi_seconds")] int ToiSeconds,
    [property: JsonPropertyName("headshot_url")] string? HeadshotUrl);

internal sealed record NhlPbpFile(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("events")] List<NhlPbpEventRecord> Events);

internal sealed record NhlPbpEventRecord(
    [property: JsonPropertyName("event_id")] int EventId,
    [property: JsonPropertyName("period")] int Period,
    [property: JsonPropertyName("time_in_period")] string TimeInPeriod,
    [property: JsonPropertyName("time_remaining")] string TimeRemaining,
    [property: JsonPropertyName("seconds_remaining")] double? SecondsRemaining,
    [property: JsonPropertyName("situation_code")] string? SituationCode,
    [property: JsonPropertyName("team_id")] int? TeamId,
    [property: JsonPropertyName("team_abbreviation")] string? TeamAbbreviation,
    [property: JsonPropertyName("player_id")] int? PlayerId,
    [property: JsonPropertyName("player_name")] string? PlayerName,
    [property: JsonPropertyName("assist1_player_id")] int? Assist1PlayerId,
    [property: JsonPropertyName("assist1_player_name")] string? Assist1PlayerName,
    [property: JsonPropertyName("assist2_player_id")] int? Assist2PlayerId,
    [property: JsonPropertyName("assist2_player_name")] string? Assist2PlayerName,
    [property: JsonPropertyName("goalie_id")] int? GoalieId,
    [property: JsonPropertyName("event_type")] string EventType,
    [property: JsonPropertyName("shot_type")] string? ShotType,
    [property: JsonPropertyName("zone_code")] string? ZoneCode,
    [property: JsonPropertyName("x_coord")] int? XCoord,
    [property: JsonPropertyName("y_coord")] int? YCoord,
    [property: JsonPropertyName("score_home")] int ScoreHome,
    [property: JsonPropertyName("score_away")] int ScoreAway,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("has_goal_replay")] bool HasGoalReplay);

internal sealed record NhlShotsFile(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("shots")] List<NhlShotRecord> Shots);

internal sealed record NhlShotRecord(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("event_id")] int EventId,
    [property: JsonPropertyName("game_date")] string GameDate,
    [property: JsonPropertyName("period")] int Period,
    [property: JsonPropertyName("time_in_period")] string TimeInPeriod,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("player_id")] int PlayerId,
    [property: JsonPropertyName("player_name")] string PlayerName,
    [property: JsonPropertyName("goalie_id")] int? GoalieId,
    [property: JsonPropertyName("goalie_name")] string? GoalieName,
    [property: JsonPropertyName("event_type")] string EventType,
    [property: JsonPropertyName("shot_type")] string ShotType,
    [property: JsonPropertyName("zone_code")] string ZoneCode,
    [property: JsonPropertyName("situation_code")] string SituationCode,
    [property: JsonPropertyName("x_coord")] int XCoord,
    [property: JsonPropertyName("y_coord")] int YCoord,
    [property: JsonPropertyName("is_goal")] bool IsGoal);

internal sealed record NhlShiftsFile(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("shifts")] List<NhlShiftRecord> Shifts);

internal sealed record NhlShiftRecord(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("player_id")] int PlayerId,
    [property: JsonPropertyName("player_name")] string PlayerName,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("period")] int Period,
    [property: JsonPropertyName("shift_number")] int ShiftNumber,
    [property: JsonPropertyName("start_time")] string StartTime,
    [property: JsonPropertyName("end_time")] string EndTime,
    [property: JsonPropertyName("start_seconds")] int StartSeconds,
    [property: JsonPropertyName("end_seconds")] int EndSeconds,
    [property: JsonPropertyName("duration_seconds")] int DurationSeconds);

internal sealed record NhlReplaysFile(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("replays")] List<NhlReplayRecord> Replays);

internal sealed record NhlReplayRecord(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("event_id")] int EventId,
    [property: JsonPropertyName("period")] int Period,
    [property: JsonPropertyName("time_in_period")] string TimeInPeriod,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("scorer_player_id")] int? ScorerPlayerId,
    [property: JsonPropertyName("scorer_name")] string ScorerName,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("home_team_abbreviation")] string HomeTeamAbbreviation,
    [property: JsonPropertyName("away_team_abbreviation")] string AwayTeamAbbreviation,
    [property: JsonPropertyName("frame_count")] int FrameCount,
    [property: JsonPropertyName("frames")] JsonElement Frames);

internal sealed record NhlTeamStatsFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("teams")] List<NhlTeamStatsRecord> Teams);

internal sealed record NhlTeamStatsRecord(
    [property: JsonPropertyName("abbreviation")] string Abbreviation,
    [property: JsonPropertyName("home_wins")] int HomeWins,
    [property: JsonPropertyName("home_losses")] int HomeLosses,
    [property: JsonPropertyName("home_ot_losses")] int HomeOtLosses,
    [property: JsonPropertyName("away_wins")] int AwayWins,
    [property: JsonPropertyName("away_losses")] int AwayLosses,
    [property: JsonPropertyName("away_ot_losses")] int AwayOtLosses,
    [property: JsonPropertyName("shots_for_per_game")] double? ShotsForPerGame,
    [property: JsonPropertyName("shots_against_per_game")] double? ShotsAgainstPerGame,
    [property: JsonPropertyName("power_play_pct")] double? PowerPlayPct,
    [property: JsonPropertyName("penalty_kill_pct")] double? PenaltyKillPct,
    [property: JsonPropertyName("faceoff_win_pct")] double? FaceoffWinPct);

internal sealed record NhlTeamGameLogsFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("logs")] List<NhlTeamGameLogRecord> Logs);

internal sealed record NhlTeamGameLogRecord(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("game_date")] string GameDate,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("opponent_abbreviation")] string OpponentAbbreviation,
    [property: JsonPropertyName("is_home")] bool IsHome,
    [property: JsonPropertyName("goals_for")] int GoalsFor,
    [property: JsonPropertyName("goals_against")] int GoalsAgainst,
    [property: JsonPropertyName("shots_for")] int ShotsFor,
    [property: JsonPropertyName("shots_against")] int ShotsAgainst,
    [property: JsonPropertyName("pp_goals")] int PpGoals,
    [property: JsonPropertyName("pp_opportunities")] int PpOpportunities,
    [property: JsonPropertyName("pk_goals_against")] int PkGoalsAgainst,
    [property: JsonPropertyName("pk_times_shorthanded")] int PkTimesShorthanded,
    [property: JsonPropertyName("faceoff_win_pct")] double? FaceoffWinPct,
    [property: JsonPropertyName("won")] bool Won,
    [property: JsonPropertyName("ot_loss")] bool OtLoss);

internal sealed record NhlSkaterGameLogsFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("logs")] List<NhlSkaterGameLogRecord> Logs);

internal sealed record NhlSkaterGameLogRecord(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("game_date")] string GameDate,
    [property: JsonPropertyName("player_id")] int PlayerId,
    [property: JsonPropertyName("player_name")] string PlayerName,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("opponent_abbreviation")] string OpponentAbbreviation,
    [property: JsonPropertyName("is_home")] bool IsHome,
    [property: JsonPropertyName("position")] string Position,
    [property: JsonPropertyName("goals")] int Goals,
    [property: JsonPropertyName("assists")] int Assists,
    [property: JsonPropertyName("points")] int Points,
    [property: JsonPropertyName("plus_minus")] int PlusMinus,
    [property: JsonPropertyName("penalty_minutes")] int PenaltyMinutes,
    [property: JsonPropertyName("power_play_goals")] int PowerPlayGoals,
    [property: JsonPropertyName("shorthanded_goals")] int ShorthandedGoals,
    [property: JsonPropertyName("game_winning_goals")] int GameWinningGoals,
    [property: JsonPropertyName("shots")] int Shots,
    [property: JsonPropertyName("toi_seconds")] int ToiSeconds,
    [property: JsonPropertyName("shifts")] int Shifts,
    [property: JsonPropertyName("faceoff_win_pct")] double? FaceoffWinPct,
    [property: JsonPropertyName("hits")] int Hits,
    [property: JsonPropertyName("blocked_shots")] int BlockedShots);

internal sealed record NhlGoalieGameLogsFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("logs")] List<NhlGoalieGameLogRecord> Logs);

internal sealed record NhlGoalieGameLogRecord(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("game_date")] string GameDate,
    [property: JsonPropertyName("player_id")] int PlayerId,
    [property: JsonPropertyName("player_name")] string PlayerName,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("opponent_abbreviation")] string OpponentAbbreviation,
    [property: JsonPropertyName("is_home")] bool IsHome,
    [property: JsonPropertyName("decision")] string Decision,
    [property: JsonPropertyName("shots_against")] int ShotsAgainst,
    [property: JsonPropertyName("saves")] int Saves,
    [property: JsonPropertyName("goals_against")] int GoalsAgainst,
    [property: JsonPropertyName("save_pct")] double? SavePct,
    [property: JsonPropertyName("shutout")] bool Shutout,
    [property: JsonPropertyName("toi_seconds")] int ToiSeconds);

internal sealed record NhlInjuriesFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("injuries")] List<NhlInjuryRecord> Injuries);

internal sealed record NhlInjuryRecord(
    [property: JsonPropertyName("injury_id")] string InjuryId,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("team_name")] string TeamName,
    [property: JsonPropertyName("player_name")] string PlayerName,
    [property: JsonPropertyName("position")] string? Position,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("injury_type")] string? InjuryType,
    [property: JsonPropertyName("return_date")] string? ReturnDate,
    [property: JsonPropertyName("short_comment")] string? ShortComment,
    [property: JsonPropertyName("updated_utc")] string? UpdatedUtc);

internal sealed record NhlHighlightsFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("highlights")] List<NhlHighlightRecord> Highlights);

internal sealed record NhlHighlightRecord(
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("away_team_abbreviation")] string AwayTeamAbbreviation,
    [property: JsonPropertyName("home_team_abbreviation")] string HomeTeamAbbreviation,
    [property: JsonPropertyName("game_date")] string GameDate);
