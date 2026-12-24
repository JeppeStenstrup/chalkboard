using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;

namespace Chalkboard.Data;

public sealed class ChalkboardPreferences
{
    public const string SectionName = "Chalkboard";
    public const string InitialDefaultTeamAbbreviation = "NYK";
    public const string InitialDefaultNhlTeamAbbreviation = "NYR";

    public SportKind FavoriteSport { get; set; } = SportKind.Nba;

    // NBA favorites
    public string DefaultTeamAbbreviation { get; set; } = InitialDefaultTeamAbbreviation;
    public string FavoriteTeamNickname { get; set; } = "Knicks";
    public string FavoriteTeamFullName { get; set; } = "New York Knicks";
    public IReadOnlySet<int> FavoritePlayerIds { get; set; } = new HashSet<int>();

    // NHL favorites
    public string DefaultNhlTeamAbbreviation { get; set; } = InitialDefaultNhlTeamAbbreviation;
    public string FavoriteNhlTeamNickname { get; set; } = "Rangers";
    public string FavoriteNhlTeamFullName { get; set; } = "New York Rangers";
    public IReadOnlySet<int> FavoriteNhlPlayerIds { get; set; } = new HashSet<int>();

    public bool Use24HourClock { get; set; }
    public string TimeZoneId { get; set; } = "America/New_York";
    public TonightSlateLayout TonightSlateLayout { get; set; } = TonightSlateLayout.FavoriteSpotlight;
}
