using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;

namespace Chalkboard.Data;

public sealed class ChalkboardPreferences
{
    public const string SectionName = "Chalkboard";

    public SportKind FavoriteSport { get; set; } = SportKind.Nba;

    // NBA favorites (null = None)
    public string? DefaultTeamAbbreviation { get; set; }
    public string? FavoriteTeamNickname { get; set; }
    public string? FavoriteTeamFullName { get; set; }
    public IReadOnlySet<int> FavoritePlayerIds { get; set; } = new HashSet<int>();

    // NHL favorites (null = None)
    public string? DefaultNhlTeamAbbreviation { get; set; }
    public string? FavoriteNhlTeamNickname { get; set; }
    public string? FavoriteNhlTeamFullName { get; set; }
    public IReadOnlySet<int> FavoriteNhlPlayerIds { get; set; } = new HashSet<int>();

    public bool HasFavoriteTeam => !string.IsNullOrWhiteSpace(DefaultTeamAbbreviation);
    public bool HasFavoriteNhlTeam => !string.IsNullOrWhiteSpace(DefaultNhlTeamAbbreviation);

    public bool IsFavoriteTeam(string? abbr) =>
        HasFavoriteTeam && string.Equals(abbr, DefaultTeamAbbreviation, StringComparison.OrdinalIgnoreCase);

    public bool IsFavoriteNhlTeam(string? abbr) =>
        HasFavoriteNhlTeam && string.Equals(abbr, DefaultNhlTeamAbbreviation, StringComparison.OrdinalIgnoreCase);

    public bool Use24HourClock { get; set; }
    public string TimeZoneId { get; set; } = "America/New_York";
    public DateFormatPreference DateFormat { get; set; } = DateFormatPreference.Ymd;
    public TonightSlateLayout TonightSlateLayout { get; set; } = TonightSlateLayout.FavoriteSpotlight;
    public ThemeMode Theme { get; set; } = ThemeMode.Dark;

    public bool IsLoaded { get; set; }
    public int? UserId { get; set; }

    public event Action? OnChanged;

    public void NotifyChanged() => OnChanged?.Invoke();

    public void ResetToDefaults(string? defaultTeamAbbreviation = null)
    {
        FavoriteSport = SportKind.Nba;
        DefaultTeamAbbreviation = string.IsNullOrWhiteSpace(defaultTeamAbbreviation)
            ? null
            : defaultTeamAbbreviation.Trim().ToUpperInvariant();
        FavoriteTeamNickname = DefaultTeamAbbreviation;
        FavoriteTeamFullName = DefaultTeamAbbreviation;
        FavoritePlayerIds = new HashSet<int>();
        DefaultNhlTeamAbbreviation = null;
        FavoriteNhlTeamNickname = null;
        FavoriteNhlTeamFullName = null;
        FavoriteNhlPlayerIds = new HashSet<int>();
        Use24HourClock = false;
        TimeZoneId = "America/New_York";
        DateFormat = DateFormatPreference.Ymd;
        TonightSlateLayout = TonightSlateLayout.FavoriteSpotlight;
        Theme = ThemeMode.Dark;
        UserId = null;
        IsLoaded = true;
    }
}
