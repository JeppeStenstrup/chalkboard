namespace Chalkboard.Data.Entities;

public sealed class FeatureFlagEntity
{
    public string Key { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedByUsername { get; set; }
}
