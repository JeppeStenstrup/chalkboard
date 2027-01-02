namespace Chalkboard.Data.Entities;

public sealed class NotableMomentEntity
{
    public long Id { get; set; }
    public string MomentKey { get; set; } = string.Empty;
    public string Sport { get; set; } = "NBA";
    public string Season { get; set; } = string.Empty;
    public string GameId { get; set; } = string.Empty;
    public string GameDate { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Severity { get; set; } = "Notable";
    public string TeamAbbreviation { get; set; } = string.Empty;
    public string OpponentAbbreviation { get; set; } = string.Empty;
    public string? PlayerName { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string MetricBadge { get; set; } = string.Empty;
    public DateTime DetectedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ModelCalibrationSnapshotEntity
{
    public string Sport { get; set; } = "NBA";
    public string Season { get; set; } = string.Empty;
    public int TotalGraded { get; set; }
    public int CorrectCount { get; set; }
    public double AccuracyPct { get; set; }
    public double BrierScore { get; set; }
    public double LogLoss { get; set; }
    public double HomePickAccuracyPct { get; set; }
    public double AwayPickAccuracyPct { get; set; }
    public double HomePredictedRatePct { get; set; }
    public double HomeActualWinRatePct { get; set; }
    public double UpsetRatePct { get; set; }
    public string BucketsJson { get; set; } = "[]";
    public string TrendJson { get; set; } = "[]";
    public DateTime ComputedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class LiveGameStateEntity
{
    public string GameKey { get; set; } = string.Empty;
    public string Sport { get; set; } = "NBA";
    public string GameId { get; set; } = string.Empty;
    public string GameDate { get; set; } = string.Empty;
    public string AwayTeamAbbreviation { get; set; } = string.Empty;
    public string HomeTeamAbbreviation { get; set; } = string.Empty;
    public int? AwayScore { get; set; }
    public int? HomeScore { get; set; }
    public int GameStatus { get; set; } = 1;
    public string StatusText { get; set; } = string.Empty;
    public int? Period { get; set; }
    public string? Clock { get; set; }
    public bool IsClutch { get; set; }
    public string? ClutchLabel { get; set; }
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
