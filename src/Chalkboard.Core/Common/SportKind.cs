namespace Chalkboard.Core.Common;

public enum SportKind
{
    Nba = 0,
    Nhl = 1
}

public static class SportKindExtensions
{
    public static string ToCode(this SportKind sport) => sport switch
    {
        SportKind.Nhl => "NHL",
        _ => "NBA"
    };

    public static string DisplayName(this SportKind sport) => sport switch
    {
        SportKind.Nhl => "NHL",
        _ => "NBA"
    };

    public static SportKind ParseOrDefault(string? value, SportKind fallback = SportKind.Nba)
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;

        return value.Trim().ToUpperInvariant() switch
        {
            "NHL" or "HOCKEY" => SportKind.Nhl,
            "NBA" or "BASKETBALL" => SportKind.Nba,
            _ => fallback
        };
    }
}
