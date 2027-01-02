namespace Chalkboard.Data.Entities;

public sealed class PrecomputedAnalyticsEntity
{
    public string CacheKey { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Season { get; set; } = string.Empty;
    public int SourceCount { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public DateTime ComputedUtc { get; set; } = DateTime.UtcNow;
}
