using Chalkboard.Core.Common;
using Chalkboard.Core.Features;
using Chalkboard.Data;
using Chalkboard.Data.Features;
using Chalkboard.Data.Ingestion;

namespace Chalkboard.Web.State;

/// <summary>
/// Per-circuit active sport state initialized from the user's saved FavoriteSport preference
/// and gated by the sports.nhl feature flag (with Admins always retaining NHL access).
/// </summary>
public sealed class SportState(
    ChalkboardPreferences preferences,
    IngestionOptions ingestionOptions,
    FeatureFlagCache featureFlags)
{
    public bool IsAdmin { get; private set; }

    public bool CanAccessNhl =>
        IsAdmin || (ingestionOptions.EnableNhl && featureFlags.IsFeatureEnabled(FeatureKeys.SportNhl));

    public SportKind ActiveSport { get; private set; } =
        (ingestionOptions.EnableNhl && featureFlags.IsFeatureEnabled(FeatureKeys.SportNhl))
            ? preferences.FavoriteSport
            : SportKind.Nba;

    public bool IsNhl => ActiveSport == SportKind.Nhl;
    public bool IsNba => ActiveSport == SportKind.Nba;

    public event Action? OnChanged;

    private bool _initialized;

    public void InitializeForUser(bool isAdmin, SportKind preferredSport)
    {
        var adminChanged = IsAdmin != isAdmin;
        IsAdmin = isAdmin;

        if (!_initialized)
        {
            _initialized = true;
            var resolved = CanAccessNhl ? preferredSport : SportKind.Nba;
            if (ActiveSport != resolved)
            {
                ActiveSport = resolved;
                OnChanged?.Invoke();
                return;
            }
        }
        else if (!CanAccessNhl && ActiveSport == SportKind.Nhl)
        {
            ActiveSport = SportKind.Nba;
            OnChanged?.Invoke();
            return;
        }

        if (adminChanged)
        {
            OnChanged?.Invoke();
        }
    }

    public void SetSport(SportKind sport)
    {
        if (!CanAccessNhl)
            sport = SportKind.Nba;

        if (ActiveSport == sport)
            return;

        ActiveSport = sport;
        OnChanged?.Invoke();
    }
}
