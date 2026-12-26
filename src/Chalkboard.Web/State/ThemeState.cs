using Chalkboard.Core.Common;
using Chalkboard.Data;

namespace Chalkboard.Web.State;

/// <summary>
/// Per-circuit active UI theme state (Dark by default), synchronized with the user's saved Theme preference.
/// </summary>
public sealed class ThemeState(ChalkboardPreferences preferences)
{
    public ThemeMode ActiveTheme { get; private set; } = preferences.Theme;

    public bool IsDark => ActiveTheme == ThemeMode.Dark;
    public bool IsLight => ActiveTheme == ThemeMode.Light;

    public event Action? OnChanged;

    private bool _initialized;

    public void InitializeForUser(ThemeMode preferredTheme)
    {
        if (!_initialized)
        {
            _initialized = true;
            if (ActiveTheme != preferredTheme)
            {
                ActiveTheme = preferredTheme;
                OnChanged?.Invoke();
            }
        }
    }

    public void SetTheme(ThemeMode theme)
    {
        if (ActiveTheme == theme)
            return;

        ActiveTheme = theme;
        OnChanged?.Invoke();
    }
}
