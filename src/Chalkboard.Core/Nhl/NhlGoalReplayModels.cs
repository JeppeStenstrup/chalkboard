using System.Text.Json.Serialization;

namespace Chalkboard.Core.Nhl;

public sealed record NhlGoalReplayEntityPoint(
    [property: JsonPropertyName("is_puck")] bool IsPuck,
    [property: JsonPropertyName("player_id")] int? PlayerId,
    [property: JsonPropertyName("team_abbrev")] string? TeamAbbrev,
    [property: JsonPropertyName("sweater")] int? Sweater,
    [property: JsonPropertyName("x")] double X,
    [property: JsonPropertyName("y")] double Y);

public sealed record NhlGoalReplayFrame(
    [property: JsonPropertyName("ts")] long Timestamp,
    [property: JsonPropertyName("entities")] IReadOnlyList<NhlGoalReplayEntityPoint> Entities);

public sealed record NhlGoalReplayDto(
    string GameId,
    int EventId,
    int Period,
    string TimeInPeriod,
    string TeamAbbreviation,
    int? ScorerPlayerId,
    string ScorerName,
    string Description,
    string HomeTeamAbbreviation,
    string AwayTeamAbbreviation,
    IReadOnlyList<NhlGoalReplayFrame> Frames);
