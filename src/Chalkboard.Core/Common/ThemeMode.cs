namespace Chalkboard.Core.Common;

public enum ThemeMode
{
    Dark = 0,
    Light = 1
}

public static class ThemeModeExtensions
{
    public static string ToCode(this ThemeMode theme) => theme switch
    {
        ThemeMode.Light => "light",
        _ => "dark"
    };

    public static string DisplayName(this ThemeMode theme) => theme switch
    {
        ThemeMode.Light => "Light",
        _ => "Dark"
    };

    public static ThemeMode ParseOrDefault(string? value, ThemeMode fallback = ThemeMode.Dark)
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;

        return value.Trim().ToLowerInvariant() switch
        {
            "light" => ThemeMode.Light,
            "dark" => ThemeMode.Dark,
            _ => fallback
        };
    }
}
