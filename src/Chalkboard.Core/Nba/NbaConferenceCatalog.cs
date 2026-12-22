namespace Chalkboard.Core.Nba;

public sealed record TeamAlignmentInfo(string Conference, string Division);

public static class NbaConferenceCatalog
{
    public static readonly IReadOnlyList<string> Conferences = ["East", "West"];

    public static readonly IReadOnlyList<string> Divisions =
    [
        "Atlantic",
        "Central",
        "Southeast",
        "Northwest",
        "Pacific",
        "Southwest"
    ];

    private static readonly Dictionary<string, TeamAlignmentInfo> ByAbbr = new(StringComparer.OrdinalIgnoreCase)
    {
        // Eastern Conference — Atlantic
        ["BOS"] = new("East", "Atlantic"),
        ["BKN"] = new("East", "Atlantic"),
        ["NYK"] = new("East", "Atlantic"),
        ["PHI"] = new("East", "Atlantic"),
        ["TOR"] = new("East", "Atlantic"),

        // Eastern Conference — Central
        ["CHI"] = new("East", "Central"),
        ["CLE"] = new("East", "Central"),
        ["DET"] = new("East", "Central"),
        ["IND"] = new("East", "Central"),
        ["MIL"] = new("East", "Central"),

        // Eastern Conference — Southeast
        ["ATL"] = new("East", "Southeast"),
        ["CHA"] = new("East", "Southeast"),
        ["MIA"] = new("East", "Southeast"),
        ["ORL"] = new("East", "Southeast"),
        ["WAS"] = new("East", "Southeast"),

        // Western Conference — Northwest
        ["DEN"] = new("West", "Northwest"),
        ["MIN"] = new("West", "Northwest"),
        ["OKC"] = new("West", "Northwest"),
        ["POR"] = new("West", "Northwest"),
        ["UTA"] = new("West", "Northwest"),

        // Western Conference — Pacific
        ["GSW"] = new("West", "Pacific"),
        ["LAC"] = new("West", "Pacific"),
        ["LAL"] = new("West", "Pacific"),
        ["PHX"] = new("West", "Pacific"),
        ["SAC"] = new("West", "Pacific"),

        // Western Conference — Southwest
        ["DAL"] = new("West", "Southwest"),
        ["HOU"] = new("West", "Southwest"),
        ["MEM"] = new("West", "Southwest"),
        ["NOP"] = new("West", "Southwest"),
        ["SAS"] = new("West", "Southwest")
    };

    public static TeamAlignmentInfo GetAlignment(string? teamAbbreviation) =>
        !string.IsNullOrWhiteSpace(teamAbbreviation) && ByAbbr.TryGetValue(teamAbbreviation.Trim(), out var info)
            ? info
            : new TeamAlignmentInfo("NBA", "Other");
}
