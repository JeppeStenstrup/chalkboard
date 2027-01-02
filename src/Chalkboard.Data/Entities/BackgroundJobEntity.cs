namespace Chalkboard.Data.Entities;

public sealed class BackgroundJobEntity
{
    public long Id { get; set; }
    public string JobType { get; set; } = string.Empty;
    public string Lane { get; set; } = "Fast";
    public string Scope { get; set; } = "System";
    public string Label { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "Queued";
    public string? Phase { get; set; }
    public int? ProgressCurrent { get; set; }
    public int? ProgressTotal { get; set; }
    public string? ProgressDetail { get; set; }
    public string? LogTail { get; set; }
    public string RequestedBy { get; set; } = "System";
    public DateTime RequestedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? StartedUtc { get; set; }
    public DateTime? FinishedUtc { get; set; }
    public DateTime? HeartbeatUtc { get; set; }
    public string? WorkerInstance { get; set; }
    public bool CancelRequested { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ResultSummary { get; set; }
    public long? ScraperRunId { get; set; }
}
