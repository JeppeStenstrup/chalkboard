namespace Chalkboard.Data.Entities;

public sealed class NbaTeamDnaStatEntity
{
    public long Id { get; set; }
    public string Season { get; set; } = string.Empty;
    public string SeasonType { get; set; } = string.Empty;
    public int TeamId { get; set; }
    public string TeamAbbreviation { get; set; } = string.Empty;
    public string TeamName { get; set; } = string.Empty;
    public int GamesPlayed { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }

    public double? OffRating { get; set; }
    public double? DefRating { get; set; }
    public double? NetRating { get; set; }
    public double? Pace { get; set; }
    public double? EfgPct { get; set; }
    public double? TsPct { get; set; }
    public double? AstPct { get; set; }
    public double? OrebPct { get; set; }
    public double? DrebPct { get; set; }
    public double? TovPct { get; set; }

    public double? PtsPerGame { get; set; }
    public double? Fg3aRatePct { get; set; }
    public double? Fg3Pct { get; set; }
    public double? FtRatePct { get; set; }
    public double? StlPerGame { get; set; }
    public double? BlkPerGame { get; set; }

    public double? OppPtsPerGame { get; set; }
    public double? OppEfgPct { get; set; }
    public double? OppFg3aRatePct { get; set; }
    public double? OppFg3Pct { get; set; }
    public double? OppFtRatePct { get; set; }
    public double? OppTovPerGame { get; set; }
    public double? OppOrebPerGame { get; set; }

    // Offensive shot-zone profile
    public double? OffRimFreqPct { get; set; }
    public double? OffRimFgPct { get; set; }
    public double? OffPaintNonRaFreqPct { get; set; }
    public double? OffPaintNonRaFgPct { get; set; }
    public double? OffMidFreqPct { get; set; }
    public double? OffMidFgPct { get; set; }
    public double? OffCorner3FreqPct { get; set; }
    public double? OffCorner3FgPct { get; set; }
    public double? OffAtb3FreqPct { get; set; }
    public double? OffAtb3FgPct { get; set; }

    // Defensive shot-zone profile
    public double? OppRimFreqPct { get; set; }
    public double? OppRimFgPct { get; set; }
    public double? OppPaintNonRaFreqPct { get; set; }
    public double? OppPaintNonRaFgPct { get; set; }
    public double? OppMidFreqPct { get; set; }
    public double? OppMidFgPct { get; set; }
    public double? OppCorner3FreqPct { get; set; }
    public double? OppCorner3FgPct { get; set; }
    public double? OppAtb3FreqPct { get; set; }
    public double? OppAtb3FgPct { get; set; }
}

public sealed class TeamDnaSnapshotEntity
{
    public long Id { get; set; }
    public string Sport { get; set; } = "NBA";
    public string Season { get; set; } = string.Empty;
    public string TeamAbbreviation { get; set; } = string.Empty;
    public string TeamFullName { get; set; } = string.Empty;
    public string SnapshotDate { get; set; } = string.Empty;
    public string SummaryTagline { get; set; } = string.Empty;
    public double VolatilityScore { get; set; }
    public string VolatilityLabel { get; set; } = string.Empty;
    public string ArchetypesJson { get; set; } = "[]";
    public string AxesJson { get; set; } = "[]";
    public DateTime CapturedUtc { get; set; }
}

public sealed class GamePredictionSnapshotEntity
{
    public long Id { get; set; }
    public string Sport { get; set; } = "NBA";
    public string Season { get; set; } = string.Empty;
    public string GameId { get; set; } = string.Empty;
    public string GameDate { get; set; } = string.Empty;
    public string AwayTeamAbbreviation { get; set; } = string.Empty;
    public string HomeTeamAbbreviation { get; set; } = string.Empty;
    public DateTime CapturedUtc { get; set; }

    public double HomeWinProbabilityPct { get; set; }
    public double AwayWinProbabilityPct { get; set; }
    public double ProjectedHomeMargin { get; set; }
    public string MarginUnit { get; set; } = "pts";
    public string ConfidenceLabel { get; set; } = string.Empty;
    public string FavoredTeamAbbreviation { get; set; } = string.Empty;
    public double VolatilityScore { get; set; }
    public string VolatilityLabel { get; set; } = string.Empty;
    public double DnaClashHomeDelta { get; set; }

    public string PredictionJson { get; set; } = "{}";
    public string KeysJson { get; set; } = "[]";
    public string AwayDnaJson { get; set; } = "{}";
    public string HomeDnaJson { get; set; } = "{}";

    public bool IsGraded { get; set; }
    public int? ActualAwayScore { get; set; }
    public int? ActualHomeScore { get; set; }
    public bool? PredictionCorrect { get; set; }
    public bool? WasUpset { get; set; }
    public DateTime? GradedUtc { get; set; }
}
