namespace Chalkboard.Data.Entities;

public sealed class UsageEventEntity
{
    public long Id { get; set; }
    public DateTime OccurredUtc { get; set; } = DateTime.UtcNow;
    public string DayUtc { get; set; } = string.Empty;
    public string EventType { get; set; } = "page_view";
    public string TrafficClass { get; set; } = "human";
    public string Sport { get; set; } = "NBA";
    public string RouteTemplate { get; set; } = "/";
    public string? TargetKey { get; set; }
    public string? TargetLabel { get; set; }
    public string ReferrerHost { get; set; } = "direct";
    public string VisitorHash { get; set; } = string.Empty;
    public bool IsReturning { get; set; }
    public string? UserAgentFamily { get; set; }
}

public sealed class UsageDailyRollupEntity
{
    public long Id { get; set; }
    public string DayUtc { get; set; } = string.Empty;
    public string DimensionType { get; set; } = string.Empty;
    public string DimensionKey { get; set; } = string.Empty;
    public string? DimensionLabel { get; set; }
    public int EventCount { get; set; }
    public int UniqueVisitors { get; set; }
    public int ReturningVisitors { get; set; }
    public int SocialUnfurls { get; set; }
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
