using Chalkboard.Core.Common;
using Chalkboard.Data;

namespace Chalkboard.Web.State;

/// <summary>
/// Per-circuit active sport state initialized from the user's saved FavoriteSport preference.
/// </summary>
public sealed class SportState(ChalkboardPreferences preferences)
{
    public SportKind ActiveSport { get; private set; } = preferences.FavoriteSport;

    public bool IsNhl => ActiveSport == SportKind.Nhl;
    public bool IsNba => ActiveSport == SportKind.Nba;

    public event Action? OnChanged;

    public void SetSport(SportKind sport)
    {
        if (ActiveSport == sport)
            return;

        ActiveSport = sport;
        OnChanged?.Invoke();
    }
}
