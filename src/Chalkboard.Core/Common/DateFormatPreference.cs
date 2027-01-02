using System.Globalization;

namespace Chalkboard.Core.Common;

public enum DateFormatPreference
{
    Ymd = 0,
    Dmy = 1,
    Mdy = 2
}

public static class DateFormatPreferenceExtensions
{
    public static string ToCode(this DateFormatPreference format) => format switch
    {
        DateFormatPreference.Dmy => "dmy",
        DateFormatPreference.Mdy => "mdy",
        _ => "ymd"
    };

    public static string DisplayName(this DateFormatPreference format) => format switch
    {
        DateFormatPreference.Dmy => "DD.MM.YYYY",
        DateFormatPreference.Mdy => "MM.DD.YYYY",
        _ => "YYYY.MM.DD"
    };

    public static string Pattern(this DateFormatPreference format) => format switch
    {
        DateFormatPreference.Dmy => "dd.MM.yyyy",
        DateFormatPreference.Mdy => "MM.dd.yyyy",
        _ => "yyyy.MM.dd"
    };

    public static string ShortPattern(this DateFormatPreference format) => format switch
    {
        DateFormatPreference.Dmy => "dd.MM",
        DateFormatPreference.Mdy => "MM.dd",
        _ => "MM.dd"
    };

    public static bool StartsWeekOnMonday(this DateFormatPreference format) =>
        format != DateFormatPreference.Mdy;

    public static DateFormatPreference ParseOrDefault(
        string? value,
        DateFormatPreference fallback = DateFormatPreference.Ymd)
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;

        return value.Trim().ToLowerInvariant() switch
        {
            "ymd" or "iso" or "yyyy.mm.dd" or "yyyy-mm-dd" => DateFormatPreference.Ymd,
            "dmy" or "dmy-dot" or "dmy-slash" or "dd.mm.yyyy" or "dd/mm/yyyy" => DateFormatPreference.Dmy,
            "mdy" or "mdy-dot" or "mdy-slash" or "mm.dd.yyyy" or "mm/dd/yyyy" => DateFormatPreference.Mdy,
            _ => fallback
        };
    }

    public static string Format(this DateFormatPreference format, DateOnly date) =>
        date.ToString(format.Pattern(), CultureInfo.InvariantCulture);

    public static string FormatShort(this DateFormatPreference format, DateOnly date) =>
        date.ToString(format.ShortPattern(), CultureInfo.InvariantCulture);

    public static string Format(this DateFormatPreference format, string? rawDate) =>
        TryParseCanonicalDate(rawDate, out var parsed)
            ? format.Format(parsed)
            : rawDate ?? string.Empty;

    public static string FormatShort(this DateFormatPreference format, string? rawDate) =>
        TryParseCanonicalDate(rawDate, out var parsed)
            ? format.FormatShort(parsed)
            : rawDate ?? string.Empty;

    public static bool TryParseCanonicalDate(string? rawDate, out DateOnly date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(rawDate))
            return false;

        var trimmed = rawDate.Trim();

        if (trimmed.Length >= 10
            && DateOnly.TryParseExact(
                trimmed[..10],
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out date))
        {
            return true;
        }

        if (trimmed.Length == 8
            && DateOnly.TryParseExact(
                trimmed,
                "yyyyMMdd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out date))
        {
            return true;
        }

        if (DateOnly.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            return true;
        }

        return false;
    }

    public static bool TryParseInput(this DateFormatPreference format, string? input, out DateOnly date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(input))
            return false;

        var trimmed = input.Trim();

        string[] preferredFormats = format switch
        {
            DateFormatPreference.Dmy =>
            [
                "dd.MM.yyyy", "d.M.yyyy", "dd.M.yyyy", "d.MM.yyyy",
                "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy"
            ],
            DateFormatPreference.Mdy =>
            [
                "MM.dd.yyyy", "M.d.yyyy", "MM.d.yyyy", "M.dd.yyyy",
                "MM/dd/yyyy", "M/d/yyyy", "MM-dd-yyyy", "M-d-yyyy"
            ],
            _ =>
            [
                "yyyy.MM.dd", "yyyy.M.d", "yyyy.MM.d", "yyyy.M.dd",
                "yyyy-MM-dd", "yyyy-M-d", "yyyy/MM/dd", "yyyy/M/d"
            ]
        };

        if (DateOnly.TryParseExact(trimmed, preferredFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            return true;
        }

        // Always accept canonical YYYY-MM-DD / YYYY.MM.DD fallback when pasting ISO dates.
        if (format != DateFormatPreference.Ymd
            && DateOnly.TryParseExact(
                trimmed,
                ["yyyy-MM-dd", "yyyy.MM.dd"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out date))
        {
            return true;
        }

        return false;
    }
}
