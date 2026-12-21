using System.Text.Json.Serialization;

namespace Chalkboard.Data.Ingestion;

internal sealed record ScraperManifest(
    [property: JsonPropertyName("schema_version")] string SchemaVersion,
    [property: JsonPropertyName("generated_utc")] string GeneratedUtc,
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("files")] List<ManifestFileEntry> Files);

internal sealed record ManifestFileEntry(
    [property: JsonPropertyName("dataset")] string Dataset,
    [property: JsonPropertyName("relative_path")] string RelativePath,
    [property: JsonPropertyName("record_count")] int RecordCount,
    [property: JsonPropertyName("sha256")] string Sha256,
    [property: JsonPropertyName("size_bytes")] long SizeBytes,
    [property: JsonPropertyName("updated_utc")] string UpdatedUtc);

internal sealed record TeamsFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("teams")] List<TeamRecord> Teams);

internal sealed record TeamRecord(
    [property: JsonPropertyName("team_id")] int TeamId,
    [property: JsonPropertyName("abbreviation")] string Abbreviation,
    [property: JsonPropertyName("full_name")] string FullName,
    [property: JsonPropertyName("nickname")] string Nickname,
    [property: JsonPropertyName("city")] string City,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("year_founded")] int? YearFounded);

internal sealed record PlayersFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("players")] List<PlayerRecord> Players);

internal sealed record PlayerRecord(
    [property: JsonPropertyName("player_id")] int PlayerId,
    [property: JsonPropertyName("full_name")] string FullName,
    [property: JsonPropertyName("team_id")] int? TeamId,
    [property: JsonPropertyName("team_abbreviation")] string? TeamAbbreviation,
    [property: JsonPropertyName("is_active")] bool IsActive,
    [property: JsonPropertyName("from_year")] string? FromYear,
    [property: JsonPropertyName("to_year")] string? ToYear);

internal sealed record ShotsFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("season_type")] string SeasonType,
    [property: JsonPropertyName("team_id")] int TeamId,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("shots")] List<ShotRecord> Shots);

internal sealed record ShotRecord(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("game_event_id")] int GameEventId,
    [property: JsonPropertyName("game_date")] string GameDate,
    [property: JsonPropertyName("player_id")] int PlayerId,
    [property: JsonPropertyName("player_name")] string PlayerName,
    [property: JsonPropertyName("team_id")] int TeamId,
    [property: JsonPropertyName("period")] int Period,
    [property: JsonPropertyName("minutes_remaining")] int MinutesRemaining,
    [property: JsonPropertyName("seconds_remaining")] int SecondsRemaining,
    [property: JsonPropertyName("action_type")] string ActionType,
    [property: JsonPropertyName("shot_type")] string ShotType,
    [property: JsonPropertyName("shot_zone_basic")] string ShotZoneBasic,
    [property: JsonPropertyName("shot_zone_area")] string ShotZoneArea,
    [property: JsonPropertyName("shot_zone_range")] string ShotZoneRange,
    [property: JsonPropertyName("shot_distance")] int ShotDistance,
    [property: JsonPropertyName("loc_x")] int LocX,
    [property: JsonPropertyName("loc_y")] int LocY,
    [property: JsonPropertyName("made")] bool Made);

internal sealed record PlayTypesFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("season_type")] string SeasonType,
    [property: JsonPropertyName("play_types")] List<PlayTypeRecord> PlayTypes);

internal sealed record PlayTypeRecord(
    [property: JsonPropertyName("entity_type")] string EntityType,
    [property: JsonPropertyName("team_id")] int? TeamId,
    [property: JsonPropertyName("team_abbreviation")] string TeamAbbreviation,
    [property: JsonPropertyName("team_name")] string TeamName,
    [property: JsonPropertyName("player_id")] int? PlayerId,
    [property: JsonPropertyName("player_name")] string? PlayerName,
    [property: JsonPropertyName("play_type")] string PlayType,
    [property: JsonPropertyName("type_grouping")] string TypeGrouping,
    [property: JsonPropertyName("games_played")] int GamesPlayed,
    [property: JsonPropertyName("possessions_per_game")] double? PossessionsPerGame,
    [property: JsonPropertyName("frequency_pct")] double? FrequencyPct,
    [property: JsonPropertyName("points_per_possession")] double? PointsPerPossession,
    [property: JsonPropertyName("fg_pct")] double? FgPct,
    [property: JsonPropertyName("efg_pct")] double? EfgPct,
    [property: JsonPropertyName("points_per_game")] double? PointsPerGame,
    [property: JsonPropertyName("percentile")] double? Percentile);

internal sealed record GamesFile(
    [property: JsonPropertyName("season")] string Season,
    [property: JsonPropertyName("season_type")] string SeasonType,
    [property: JsonPropertyName("games")] List<GameRecord> Games);

internal sealed record GameRecord(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("game_date")] string GameDate,
    [property: JsonPropertyName("home_team_id")] int? HomeTeamId,
    [property: JsonPropertyName("home_team_abbreviation")] string? HomeTeamAbbreviation,
    [property: JsonPropertyName("home_score")] int? HomeScore,
    [property: JsonPropertyName("away_team_id")] int? AwayTeamId,
    [property: JsonPropertyName("away_team_abbreviation")] string? AwayTeamAbbreviation,
    [property: JsonPropertyName("away_score")] int? AwayScore);

internal sealed record PbpFile(
    [property: JsonPropertyName("game_id")] string GameId,
    [property: JsonPropertyName("game_date")] string GameDate,
    [property: JsonPropertyName("home_team_abbreviation")] string? HomeTeamAbbreviation,
    [property: JsonPropertyName("away_team_abbreviation")] string? AwayTeamAbbreviation,
    [property: JsonPropertyName("events")] List<PbpEventRecord> Events);

internal sealed record PbpEventRecord(
    [property: JsonPropertyName("action_number")] int ActionNumber,
    [property: JsonPropertyName("period")] int Period,
    [property: JsonPropertyName("clock")] string Clock,
    [property: JsonPropertyName("seconds_remaining")] double? SecondsRemaining,
    [property: JsonPropertyName("team_id")] int? TeamId,
    [property: JsonPropertyName("team_abbreviation")] string? TeamAbbreviation,
    [property: JsonPropertyName("player_id")] int? PlayerId,
    [property: JsonPropertyName("player_name")] string? PlayerName,
    [property: JsonPropertyName("action_type")] string ActionType,
    [property: JsonPropertyName("sub_type")] string? SubType,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("score_home")] int ScoreHome,
    [property: JsonPropertyName("score_away")] int ScoreAway,
    [property: JsonPropertyName("score_margin")] int ScoreMargin,
    [property: JsonPropertyName("is_field_goal")] bool IsFieldGoal,
    [property: JsonPropertyName("shot_result")] string? ShotResult,
    [property: JsonPropertyName("x_legacy")] int? XLegacy,
    [property: JsonPropertyName("y_legacy")] int? YLegacy,
    [property: JsonPropertyName("is_clutch")] bool IsClutch);
