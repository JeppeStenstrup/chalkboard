namespace Chalkboard.Data;

public sealed class ChalkboardPreferences
{
    public const string SectionName = "Chalkboard";
    public const string KnicksAbbreviation = "NYK";

    public string DefaultTeamAbbreviation { get; set; } = KnicksAbbreviation;
}
