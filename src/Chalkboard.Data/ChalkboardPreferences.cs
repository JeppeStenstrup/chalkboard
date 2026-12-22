namespace Chalkboard.Data;

public sealed class ChalkboardPreferences
{
    public const string SectionName = "Chalkboard";
    public const string InitialDefaultTeamAbbreviation = "NYK";

    public string DefaultTeamAbbreviation { get; set; } = InitialDefaultTeamAbbreviation;
    public string FavoriteTeamNickname { get; set; } = "Knicks";
    public string FavoriteTeamFullName { get; set; } = "New York Knicks";
    public IReadOnlySet<int> FavoritePlayerIds { get; set; } = new HashSet<int>();
    public bool Use24HourClock { get; set; }
    public string TimeZoneId { get; set; } = "America/New_York";
}
