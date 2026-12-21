using System.Text.Json.Serialization;

namespace Chalkboard.Core.Playbook;

/// <summary>
/// Coordinate space matches NBA ShotChartDetail (tenths of a foot):
/// Basket center is (0, 0), sidelines are x = -250..250, baseline is y = -47, half-court is y = 422.
/// </summary>
public sealed record PlaybookSeedDocument(
    [property: JsonPropertyName("schema_version")] string SchemaVersion,
    [property: JsonPropertyName("plays")] List<PlaybookPlay> Plays);

public sealed record PlaybookPlay(
    [property: JsonPropertyName("slug")] string Slug,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("difficulty")] string Difficulty,
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("synergy_play_type")] string? SynergyPlayType,
    [property: JsonPropertyName("primary_read")] string PrimaryRead,
    [property: JsonPropertyName("key_cues")] List<string> KeyCues,
    [property: JsonPropertyName("keyframes")] List<PlayKeyframe> Keyframes,
    [property: JsonPropertyName("coverages")] List<DefensiveCoverageVariant> Coverages);

public sealed record PlayKeyframe(
    [property: JsonPropertyName("step")] int Step,
    [property: JsonPropertyName("caption")] string Caption,
    [property: JsonPropertyName("duration_ms")] int DurationMs,
    [property: JsonPropertyName("ball_holder_id")] string BallHolderId,
    [property: JsonPropertyName("offense")] List<PlayerPlacement> Offense,
    [property: JsonPropertyName("defense")] List<PlayerPlacement> Defense,
    [property: JsonPropertyName("actions")] List<CourtAction> Actions);

public sealed record PlayerPlacement(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("x")] int X,
    [property: JsonPropertyName("y")] int Y);

public sealed record CourtAction(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("from_player_id")] string FromPlayerId,
    [property: JsonPropertyName("to_player_id")] string? ToPlayerId = null,
    [property: JsonPropertyName("target_x")] int? TargetX = null,
    [property: JsonPropertyName("target_y")] int? TargetY = null);

public sealed record DefensiveCoverageVariant(
    [property: JsonPropertyName("coverage")] string Coverage,
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("read_answer")] string ReadAnswer,
    [property: JsonPropertyName("counter_action")] string CounterAction,
    [property: JsonPropertyName("keyframes")] List<PlayKeyframe> Keyframes);
