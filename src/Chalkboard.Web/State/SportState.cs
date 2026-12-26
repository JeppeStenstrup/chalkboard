using Chalkboard.Core.Common;
using Chalkboard.Data;
using Chalkboard.Data.Ingestion;

namespace Chalkboard.Web.State;

/// <summary>
/// Per-circuit active sport state initialized from the user's saved FavoriteSport preference.
/// </summary>
public sealed class SportState(ChalkboardPreferences preferences, IngestionOptions ingestionOptions)
{
    public SportKind ActiveSport { get; private set; } =
        ingestionOptions.EnableNhl ? preferences.FavoriteSport : SportKind.Nba;

    public bool IsNhl => ActiveSport == SportKind.Nhl;
    public bool IsNba => ActiveSport == SportKind.Nba;

    public event Action? OnChanged;

    public void SetSport(SportKind sport)
    {
        if (!ingestionOptions.EnableNhl)
            sport = SportKind.Nba;

        if (ActiveSport == sport)
            return;

        ActiveSport = sport;
        OnChanged?.Invoke();
    }
}
