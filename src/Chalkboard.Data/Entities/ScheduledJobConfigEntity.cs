namespace Chalkboard.Data.Entities;

public sealed class ScheduledJobConfigEntity
{
    public string Key { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public string? UpdatedBy { get; set; }
}
