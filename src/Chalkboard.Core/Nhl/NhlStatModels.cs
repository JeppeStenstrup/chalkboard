using Chalkboard.Core.Nba;

namespace Chalkboard.Core.Nhl;

public sealed record NhlSkaterSeasonDto(
    int PlayerId,
    string PlayerName,
    string TeamAbbreviation,
    string Position,
    int GamesPlayed,
    int Goals,
    int Assists,
    int Points,
    int PlusMinus,
    int PenaltyMinutes,
    int PowerPlayGoals,
    int ShorthandedGoals,
    int GameWinningGoals,
    int OvertimeGoals,
    int Shots,
    double ShootingPct,
    double AvgToiMinutes,
    double AvgShiftsPerGame,
    double FaceoffWinPct,
    string? BirthCountry = null,
    int? SweaterNumber = null,
    string? ShootsCatches = null);

public sealed record NhlGoalieSeasonDto(
    int PlayerId,
    string PlayerName,
    string TeamAbbreviation,
    int GamesPlayed,
    int GamesStarted,
    int Wins,
    int Losses,
    int OtLosses,
    double GoalsAgainstAvg,
    double SavePct,
    int ShotsAgainst,
    int Saves,
    int GoalsAgainst,
    int Shutouts,
    double ToiMinutes);

public sealed record NhlSkaterGameLogDto(
    string GameId,
    string GameDate,
    int PlayerId,
    string PlayerName,
    string TeamAbbreviation,
    string OpponentAbbreviation,
    bool IsHome,
    string Position,
    int Goals,
    int Assists,
    int Points,
    int PlusMinus,
    int PenaltyMinutes,
    int PowerPlayGoals,
    int ShorthandedGoals,
    int GameWinningGoals,
    int Shots,
    double ToiMinutes,
    int Shifts,
    double? FaceoffWinPct);

public sealed record NhlGoalieGameLogDto(
    string GameId,
    string GameDate,
    int PlayerId,
    string PlayerName,
    string TeamAbbreviation,
    string OpponentAbbreviation,
    bool IsHome,
    string Decision,
    int ShotsAgainst,
    int Saves,
    int GoalsAgainst,
    double SavePct,
    bool Shutout,
    double ToiMinutes);

public static class NhlStatFieldCatalog
{
    public static IReadOnlyList<StatFieldDefinition> SkaterSeasonFields { get; } =
    [
        new("pts", "PTS", "Scoring"),
        new("g", "G", "Scoring"),
        new("a", "A", "Scoring"),
        new("sog", "SOG", "Shooting"),
        new("sh_pct", "SH%", "Shooting", IsPercentage: true),
        new("ppg", "PPG", "Special Teams"),
        new("shg", "SHG", "Special Teams"),
        new("gwg", "GWG", "Clutch"),
        new("plus_minus", "+/-", "Impact"),
        new("toi", "TOI/G", "Usage"),
        new("fo_pct", "FO%", "Faceoffs", IsPercentage: true),
        new("pim", "PIM", "Discipline"),
        new("gp", "GP", "Availability"),
    ];

    public static IReadOnlyList<StatFieldDefinition> GoalieSeasonFields { get; } =
    [
        new("w", "W", "Record"),
        new("sv_pct", "SV%", "Efficiency", IsPercentage: true),
        new("gaa", "GAA", "Efficiency"),
        new("so", "SO", "Shutouts"),
        new("sv", "SV", "Volume"),
        new("gp", "GP", "Availability"),
    ];

    public static IReadOnlyList<StatFieldDefinition> SkaterGameLogFields { get; } =
    [
        new("pts", "PTS", "Scoring"),
        new("g", "G", "Scoring"),
        new("a", "A", "Scoring"),
        new("sog", "SOG", "Shooting"),
        new("ppg", "PPG", "Special Teams"),
        new("plus_minus", "+/-", "Impact"),
        new("toi", "TOI", "Usage"),
        new("pim", "PIM", "Discipline"),
    ];

    public static double? ReadSkaterSeason(NhlSkaterSeasonDto s, string key) => key switch
    {
        "pts" => s.Points,
        "g" => s.Goals,
        "a" => s.Assists,
        "sog" => s.Shots,
        "sh_pct" => s.ShootingPct,
        "ppg" => s.PowerPlayGoals,
        "shg" => s.ShorthandedGoals,
        "gwg" => s.GameWinningGoals,
        "plus_minus" => s.PlusMinus,
        "toi" => s.AvgToiMinutes,
        "fo_pct" => s.FaceoffWinPct,
        "pim" => s.PenaltyMinutes,
        "gp" => s.GamesPlayed,
        _ => null
    };

    public static double? ReadGoalieSeason(NhlGoalieSeasonDto g, string key) => key switch
    {
        "w" => g.Wins,
        "sv_pct" => g.SavePct,
        "gaa" => g.GoalsAgainstAvg,
        "so" => g.Shutouts,
        "sv" => g.Saves,
        "gp" => g.GamesPlayed,
        _ => null
    };

    public static double? ReadSkaterGameLog(NhlSkaterGameLogDto l, string key) => key switch
    {
        "pts" => l.Points,
        "g" => l.Goals,
        "a" => l.Assists,
        "sog" => l.Shots,
        "ppg" => l.PowerPlayGoals,
        "plus_minus" => l.PlusMinus,
        "toi" => l.ToiMinutes,
        "pim" => l.PenaltyMinutes,
        _ => null
    };

    public static string GetLabel(string key) =>
        SkaterSeasonFields.FirstOrDefault(f => f.Key == key)?.Label
        ?? GoalieSeasonFields.FirstOrDefault(f => f.Key == key)?.Label
        ?? SkaterGameLogFields.FirstOrDefault(f => f.Key == key)?.Label
        ?? key.ToUpperInvariant();
}
