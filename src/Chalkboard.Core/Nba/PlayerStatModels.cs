namespace Chalkboard.Core.Nba;

public enum StatComparisonOperator
{
    GreaterThanOrEqual,
    LessThanOrEqual,
    Equal
}

public sealed record NumericStatRule(
    string StatKey,
    StatComparisonOperator Operator,
    double Value)
{
    public string OperatorSymbol => Operator switch
    {
        StatComparisonOperator.GreaterThanOrEqual => ">=",
        StatComparisonOperator.LessThanOrEqual => "<=",
        StatComparisonOperator.Equal => "=",
        _ => ">="
    };
}

public sealed record StatFieldDefinition(
    string Key,
    string Label,
    string Group,
    bool IsPercentage = false);

public sealed record PlayerSeasonStatDto(
    string Season,
    string SeasonType,
    int PlayerId,
    string PlayerName,
    int? TeamId,
    string TeamAbbreviation,
    double? Age,
    int GamesPlayed,
    int Wins,
    int Losses,
    double? WinPct,
    double MinutesPerGame,
    double Fgm,
    double Fga,
    double? FgPct,
    double Fg3m,
    double Fg3a,
    double? Fg3Pct,
    double Ftm,
    double Fta,
    double? FtPct,
    double Oreb,
    double Dreb,
    double Reb,
    double Ast,
    double Tov,
    double Stl,
    double Blk,
    double Pf,
    double Pts,
    double PlusMinus,
    int DoubleDoubles,
    int TripleDoubles,
    double? OffRating,
    double? DefRating,
    double? NetRating,
    double? AstPct,
    double? AstToRatio,
    double? RebPct,
    double? EfgPct,
    double? TsPct,
    double? UsgPct,
    double? Pace,
    double? Pie,
    int? ClutchGp,
    double? ClutchMin,
    double? ClutchPts,
    double? ClutchFgPct,
    double? ClutchFg3Pct,
    double? ClutchPlusMinus,
    string? Height,
    string? Weight,
    string? College,
    string? Country,
    string? DraftYear,
    string? DraftRound,
    string? DraftNumber)
{
    public double Stocks => Math.Round(Stl + Blk, 2);
    public double TotalMinutes => Math.Round(GamesPlayed * MinutesPerGame, 1);
    public double FtaPerFga => Fga > 0 ? Math.Round(Fta / Fga, 3) : 0;
    public bool IsUndrafted =>
        string.Equals(DraftRound, "Undrafted", StringComparison.OrdinalIgnoreCase)
        || string.Equals(DraftYear, "Undrafted", StringComparison.OrdinalIgnoreCase);

    public double? GetNumericValue(string statKey) => statKey.ToLowerInvariant() switch
    {
        "gp" => GamesPlayed,
        "w" => Wins,
        "l" => Losses,
        "w_pct" => WinPct.HasValue ? WinPct.Value * 100.0 : null,
        "min" => MinutesPerGame,
        "total_min" => TotalMinutes,
        "pts" => Pts,
        "reb" => Reb,
        "oreb" => Oreb,
        "dreb" => Dreb,
        "ast" => Ast,
        "stl" => Stl,
        "blk" => Blk,
        "stocks" => Stocks,
        "tov" => Tov,
        "pf" => Pf,
        "plus_minus" => PlusMinus,
        "dd2" => DoubleDoubles,
        "td3" => TripleDoubles,
        "fgm" => Fgm,
        "fga" => Fga,
        "fg_pct" => FgPct.HasValue ? FgPct.Value * 100.0 : null,
        "fg3m" => Fg3m,
        "fg3a" => Fg3a,
        "fg3_pct" => Fg3Pct.HasValue ? Fg3Pct.Value * 100.0 : null,
        "ftm" => Ftm,
        "fta" => Fta,
        "ft_pct" => FtPct.HasValue ? FtPct.Value * 100.0 : null,
        "efg_pct" => EfgPct.HasValue ? EfgPct.Value * 100.0 : null,
        "ts_pct" => TsPct.HasValue ? TsPct.Value * 100.0 : null,
        "usg_pct" => UsgPct.HasValue ? UsgPct.Value * 100.0 : null,
        "ast_pct" => AstPct.HasValue ? AstPct.Value * 100.0 : null,
        "ast_to" => AstToRatio,
        "reb_pct" => RebPct.HasValue ? RebPct.Value * 100.0 : null,
        "off_rating" => OffRating,
        "def_rating" => DefRating,
        "net_rating" => NetRating,
        "pace" => Pace,
        "pie" => Pie.HasValue ? Pie.Value * 100.0 : null,
        "clutch_gp" => ClutchGp,
        "clutch_pts" => ClutchPts,
        "clutch_fg_pct" => ClutchFgPct.HasValue ? ClutchFgPct.Value * 100.0 : null,
        "clutch_fg3_pct" => ClutchFg3Pct.HasValue ? ClutchFg3Pct.Value * 100.0 : null,
        "clutch_plus_minus" => ClutchPlusMinus,
        "age" => Age,
        _ => null
    };
}

public sealed record PlayerGameLogDto(
    string Season,
    string GameId,
    string GameDate,
    string Matchup,
    string? WinLoss,
    int PlayerId,
    string PlayerName,
    string TeamAbbreviation,
    double Minutes,
    int Fgm,
    int Fga,
    int Fg3m,
    int Fg3a,
    int Ftm,
    int Fta,
    int Oreb,
    int Dreb,
    int Reb,
    int Ast,
    int Tov,
    int Stl,
    int Blk,
    int Pf,
    int Pts,
    int PlusMinus)
{
    /// <summary>John Hollinger Game Score.</summary>
    public double GameScore => Math.Round(
        Pts
        + 0.4 * Fgm
        - 0.7 * Fga
        - 0.4 * (Fta - Ftm)
        + 0.7 * Oreb
        + 0.3 * Dreb
        + Stl
        + 0.7 * Ast
        + 0.7 * Blk
        - 0.4 * Pf
        - Tov,
        1);

    public int Stocks => Stl + Blk;
    public double? FgPct => Fga > 0 ? Math.Round(Fgm * 100.0 / Fga, 1) : null;
    public double? Fg3Pct => Fg3a > 0 ? Math.Round(Fg3m * 100.0 / Fg3a, 1) : null;

    public double? GetNumericValue(string statKey) => statKey.ToLowerInvariant() switch
    {
        "min" => Minutes,
        "pts" => Pts,
        "reb" => Reb,
        "oreb" => Oreb,
        "dreb" => Dreb,
        "ast" => Ast,
        "stl" => Stl,
        "blk" => Blk,
        "stocks" => Stocks,
        "tov" => Tov,
        "pf" => Pf,
        "fgm" => Fgm,
        "fga" => Fga,
        "fg_pct" => FgPct,
        "fg3m" => Fg3m,
        "fg3a" => Fg3a,
        "fg3_pct" => Fg3Pct,
        "ftm" => Ftm,
        "fta" => Fta,
        "plus_minus" => PlusMinus,
        "gmsc" => GameScore,
        _ => null
    };
}

public static class StatFieldCatalog
{
    public static readonly IReadOnlyList<StatFieldDefinition> SeasonFields =
    [
        new("pts", "PTS", "Traditional"),
        new("reb", "REB", "Traditional"),
        new("ast", "AST", "Traditional"),
        new("stl", "STL", "Traditional"),
        new("blk", "BLK", "Traditional"),
        new("stocks", "STL+BLK", "Traditional"),
        new("tov", "TOV", "Traditional"),
        new("min", "MIN", "Traditional"),
        new("gp", "GP", "Traditional"),
        new("plus_minus", "+/-", "Traditional"),
        new("dd2", "DD2", "Traditional"),
        new("td3", "TD3", "Traditional"),
        new("fg_pct", "FG%", "Shooting", IsPercentage: true),
        new("fg3m", "3PM", "Shooting"),
        new("fg3_pct", "3P%", "Shooting", IsPercentage: true),
        new("ft_pct", "FT%", "Shooting", IsPercentage: true),
        new("efg_pct", "eFG%", "Shooting", IsPercentage: true),
        new("ts_pct", "TS%", "Shooting", IsPercentage: true),
        new("usg_pct", "USG%", "Advanced", IsPercentage: true),
        new("net_rating", "NetRtg", "Advanced"),
        new("ast_to", "AST/TO", "Advanced"),
        new("pie", "PIE%", "Advanced", IsPercentage: true),
        new("clutch_pts", "Clutch PTS", "Clutch"),
        new("clutch_plus_minus", "Clutch +/-", "Clutch"),
        new("age", "Age", "Bio")
    ];

    public static readonly IReadOnlyList<StatFieldDefinition> GameLogFields =
    [
        new("pts", "PTS", "Box Score"),
        new("reb", "REB", "Box Score"),
        new("ast", "AST", "Box Score"),
        new("stl", "STL", "Box Score"),
        new("blk", "BLK", "Box Score"),
        new("stocks", "STL+BLK", "Box Score"),
        new("tov", "TOV", "Box Score"),
        new("fg3m", "3PM", "Shooting"),
        new("fg_pct", "FG%", "Shooting", IsPercentage: true),
        new("min", "MIN", "Box Score"),
        new("plus_minus", "+/-", "Box Score"),
        new("gmsc", "Game Score", "Advanced")
    ];

    public static bool Matches(double? actual, NumericStatRule rule)
    {
        if (!actual.HasValue)
        {
            return false;
        }

        return rule.Operator switch
        {
            StatComparisonOperator.GreaterThanOrEqual => actual.Value >= rule.Value - 1e-6,
            StatComparisonOperator.LessThanOrEqual => actual.Value <= rule.Value + 1e-6,
            StatComparisonOperator.Equal => Math.Abs(actual.Value - rule.Value) < 0.05,
            _ => true
        };
    }

    public static string GetLabel(string statKey) =>
        SeasonFields.FirstOrDefault(f => string.Equals(f.Key, statKey, StringComparison.OrdinalIgnoreCase))?.Label
        ?? GameLogFields.FirstOrDefault(f => string.Equals(f.Key, statKey, StringComparison.OrdinalIgnoreCase))?.Label
        ?? statKey.ToUpperInvariant();
}
