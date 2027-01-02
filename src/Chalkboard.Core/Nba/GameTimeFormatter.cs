using System.Globalization;
using Chalkboard.Core.Common;

namespace Chalkboard.Core.Nba;

public sealed record TimeZoneOption(string Id, string Label);

public static class GameTimeFormatter
{
    public const string DefaultTimeZoneId = "America/New_York";

    public static IReadOnlyList<TimeZoneOption> CommonTimeZones { get; } =
    [
        new("Europe/Copenhagen", "Copenhagen / CET (Europe/Copenhagen)"),
        new("Europe/London", "London / GMT (Europe/London)"),
        new("Europe/Berlin", "Berlin / CET (Europe/Berlin)"),
        new("Europe/Paris", "Paris / CET (Europe/Paris)"),
        new("Europe/Madrid", "Madrid / CET (Europe/Madrid)"),
        new("Europe/Athens", "Athens / EET (Europe/Athens)"),
        new("America/New_York", "US Eastern — NBA Official (America/New_York)"),
        new("America/Chicago", "US Central (America/Chicago)"),
        new("America/Denver", "US Mountain (America/Denver)"),
        new("America/Los_Angeles", "US Pacific (America/Los_Angeles)"),
        new("America/Toronto", "Toronto (America/Toronto)"),
        new("UTC", "UTC (Coordinated Universal Time)"),
        new("Asia/Tokyo", "Tokyo / JST (Asia/Tokyo)"),
        new("Australia/Sydney", "Sydney / AEST (Australia/Sydney)")
    ];

    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(DefaultTimeZoneId);
        }
        catch
        {
            return TimeZoneInfo.Utc;
        }
    }

    public static string FormatGameDate(
        string? gameTimeUtc,
        string fallbackGameDate,
        string? timeZoneId,
        DateFormatPreference dateFormat = DateFormatPreference.Ymd)
    {
        if (!TryConvertUtc(gameTimeUtc, timeZoneId, out var local))
        {
            return dateFormat.Format(fallbackGameDate);
        }

        return dateFormat.Format(DateOnly.FromDateTime(local.DateTime));
    }

    public static string FormatDate(
        string? rawDate,
        DateFormatPreference dateFormat = DateFormatPreference.Ymd) =>
        dateFormat.Format(rawDate);

    public static string FormatDate(
        DateOnly date,
        DateFormatPreference dateFormat = DateFormatPreference.Ymd) =>
        dateFormat.Format(date);

    public static string FormatShortDate(
        string? rawDate,
        DateFormatPreference dateFormat = DateFormatPreference.Ymd) =>
        dateFormat.FormatShort(rawDate);

    public static string FormatLocalDate(
        DateTime? utc,
        string? timeZoneId,
        DateFormatPreference dateFormat = DateFormatPreference.Ymd)
    {
        if (!utc.HasValue) return "—";
        var tz = ResolveTimeZone(timeZoneId);
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc), tz);
        return dateFormat.Format(DateOnly.FromDateTime(local));
    }

    public static string FormatLocalDateTime(
        DateTime? utc,
        string? timeZoneId,
        bool use24HourClock,
        DateFormatPreference dateFormat = DateFormatPreference.Ymd,
        bool includeYear = false)
    {
        if (!utc.HasValue) return "—";
        var tz = ResolveTimeZone(timeZoneId);
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc), tz);
        var datePart = includeYear
            ? dateFormat.Format(DateOnly.FromDateTime(local))
            : dateFormat.FormatShort(DateOnly.FromDateTime(local));
        var timePart = use24HourClock
            ? local.ToString("HH:mm", CultureInfo.InvariantCulture)
            : local.ToString("h:mm tt", CultureInfo.InvariantCulture);
        return $"{datePart} {timePart}";
    }

    public static string FormatTipoff(
        string? gameTimeUtc,
        string? fallbackStatusText,
        string? timeZoneId,
        bool use24HourClock)
    {
        if (!TryConvertUtc(gameTimeUtc, timeZoneId, out var local))
        {
            return fallbackStatusText ?? string.Empty;
        }

        var timePart = use24HourClock
            ? local.ToString("HH:mm", CultureInfo.InvariantCulture)
            : local.ToString("h:mm tt", CultureInfo.InvariantCulture);

        var tzAbbr = GetShortOffsetLabel(timeZoneId, local);
        return $"{timePart} {tzAbbr}";
    }

    public static string FormatPreviewNow(
        string? timeZoneId,
        bool use24HourClock,
        DateFormatPreference dateFormat = DateFormatPreference.Ymd)
    {
        var tz = ResolveTimeZone(timeZoneId);
        var local = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz);
        var datePart = dateFormat.Format(DateOnly.FromDateTime(local.DateTime));
        var timePart = use24HourClock
            ? local.ToString("HH:mm", CultureInfo.InvariantCulture)
            : local.ToString("h:mm tt", CultureInfo.InvariantCulture);

        return $"{datePart} {timePart} {GetShortOffsetLabel(timeZoneId, local)}";
    }

    public static string FormatPreviewDate(
        string? timeZoneId,
        DateFormatPreference dateFormat = DateFormatPreference.Ymd)
    {
        var tz = ResolveTimeZone(timeZoneId);
        var local = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz);
        return dateFormat.Format(DateOnly.FromDateTime(local.DateTime));
    }

    private static bool TryConvertUtc(
        string? gameTimeUtc,
        string? timeZoneId,
        out DateTimeOffset local)
    {
        local = default;
        if (string.IsNullOrWhiteSpace(gameTimeUtc))
        {
            return false;
        }

        if (!DateTimeOffset.TryParse(
                gameTimeUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var utc))
        {
            return false;
        }

        var tz = ResolveTimeZone(timeZoneId);
        local = TimeZoneInfo.ConvertTime(utc, tz);
        return true;
    }

    private static string GetShortOffsetLabel(string? timeZoneId, DateTimeOffset local)
    {
        var id = timeZoneId?.Trim() ?? DefaultTimeZoneId;
        var isDst = ResolveTimeZone(id).IsDaylightSavingTime(local);

        return id switch
        {
            "UTC" => "UTC",
            "America/New_York" or "America/Toronto" => isDst ? "EDT" : "EST",
            "America/Chicago" => isDst ? "CDT" : "CST",
            "America/Denver" => isDst ? "MDT" : "MST",
            "America/Los_Angeles" => isDst ? "PDT" : "PST",
            "Europe/London" => isDst ? "BST" : "GMT",
            "Europe/Copenhagen" or "Europe/Berlin" or "Europe/Paris" or "Europe/Madrid" => isDst ? "CEST" : "CET",
            "Europe/Athens" => isDst ? "EEST" : "EET",
            "Asia/Tokyo" => "JST",
            "Australia/Sydney" => isDst ? "AEDT" : "AEST",
            _ => $"UTC{(local.Offset >= TimeSpan.Zero ? "+" : "-")}{local.Offset:hh\\:mm}"
        };
    }
}
