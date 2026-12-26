namespace Chalkboard.Data.Entities;

public sealed class ScraperRunEntity
{
    public long Id { get; set; }
    public string Sport { get; set; } = "NBA";
    public string TriggerType { get; set; } = "Manual";
    public string Jobs { get; set; } = "all";
    public string Status { get; set; } = "Running";
    public bool UsedProxy { get; set; }
    public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedUtc { get; set; }
    public double? DurationSeconds { get; set; }
    public int FilesIngested { get; set; }
    public int RecordsUpserted { get; set; }
    public string? ErrorMessage { get; set; }
    public string? LogTail { get; set; }
}

public sealed class ScraperScheduleStateEntity
{
    public string Sport { get; set; } = "NBA";
    public bool IsAutoSchedulePaused { get; set; }
    public bool IsRunning { get; set; }
    public string? CurrentJobLabel { get; set; }
    public DateTime? LastHeartbeatUtc { get; set; }
    public DateTime? LastSuccessUtc { get; set; }
    public DateTime? LastErrorUtc { get; set; }
    public string? LastErrorMessage { get; set; }
    public DateTime? NextRunUtc { get; set; }
    public string? NextRunLabel { get; set; }
    public string? NextRunJobs { get; set; }
    public string UpcomingWavesJson { get; set; } = "[]";
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
