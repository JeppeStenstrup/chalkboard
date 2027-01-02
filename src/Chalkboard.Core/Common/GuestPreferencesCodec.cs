using System.Text;
using System.Text.Json;
using Chalkboard.Core.Dna;
using Chalkboard.Core.Nba;

namespace Chalkboard.Core.Common;

public sealed record GuestPreferencesDto(
    SportKind FavoriteSport = SportKind.Nba,
    string? FavoriteTeamAbbreviation = null,
    string? FavoriteNhlTeamAbbreviation = null,
    bool Use24HourClock = false,
    string TimeZoneId = "America/New_York",
    TonightSlateLayout TonightSlateLayout = TonightSlateLayout.FavoriteSpotlight,
    ThemeMode Theme = ThemeMode.Dark,
    IReadOnlyList<int>? FavoritePlayerIds = null,
    IReadOnlyList<int>? FavoriteNhlPlayerIds = null,
    DateFormatPreference DateFormat = DateFormatPreference.Ymd);

public static class GuestPreferencesCodec
{
    private const int MaxFavoritePlayers = 25;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public static string Encode(GuestPreferencesDto prefs)
    {
        var payload = new CookiePayload
        {
            S = prefs.FavoriteSport == SportKind.Nhl ? "nhl" : "nba",
            Nt = NormalizeAbbr(prefs.FavoriteTeamAbbreviation),
            Ht = NormalizeAbbr(prefs.FavoriteNhlTeamAbbreviation),
            C24 = prefs.Use24HourClock,
            Tz = string.IsNullOrWhiteSpace(prefs.TimeZoneId) ? GameTimeFormatter.DefaultTimeZoneId : prefs.TimeZoneId.Trim(),
            Df = prefs.DateFormat.ToCode(),
            L = prefs.TonightSlateLayout == TonightSlateLayout.ChronologicalList ? "chrono" : "fav",
            Th = prefs.Theme == ThemeMode.Light ? "light" : "dark",
            Np = (prefs.FavoritePlayerIds ?? []).Where(id => id > 0).Distinct().Take(MaxFavoritePlayers).ToArray(),
            Hp = (prefs.FavoriteNhlPlayerIds ?? []).Where(id => id > 0).Distinct().Take(MaxFavoritePlayers).ToArray()
        };

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var bytes = Encoding.UTF8.GetBytes(json);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static bool TryDecode(string? raw, out GuestPreferencesDto? prefs)
    {
        prefs = null;
        if (string.IsNullOrWhiteSpace(raw) || raw.Length > 3600)
            return false;

        try
        {
            var base64 = raw.Trim().Replace('-', '+').Replace('_', '/');
            var mod = base64.Length % 4;
            if (mod == 2) base64 += "==";
            else if (mod == 3) base64 += "=";
            else if (mod == 1) return false;

            var bytes = Convert.FromBase64String(base64);
            var json = Encoding.UTF8.GetString(bytes);
            var payload = JsonSerializer.Deserialize<CookiePayload>(json, JsonOptions);
            if (payload is null)
                return false;

            var sport = string.Equals(payload.S, "nhl", StringComparison.OrdinalIgnoreCase)
                ? SportKind.Nhl
                : SportKind.Nba;
            var layout = string.Equals(payload.L, "chrono", StringComparison.OrdinalIgnoreCase)
                ? TonightSlateLayout.ChronologicalList
                : TonightSlateLayout.FavoriteSpotlight;
            var theme = string.Equals(payload.Th, "light", StringComparison.OrdinalIgnoreCase)
                ? ThemeMode.Light
                : ThemeMode.Dark;
            var tz = string.IsNullOrWhiteSpace(payload.Tz)
                ? GameTimeFormatter.DefaultTimeZoneId
                : payload.Tz.Trim();
            var dateFormat = DateFormatPreferenceExtensions.ParseOrDefault(payload.Df);

            prefs = new GuestPreferencesDto(
                FavoriteSport: sport,
                FavoriteTeamAbbreviation: NormalizeAbbr(payload.Nt),
                FavoriteNhlTeamAbbreviation: NormalizeAbbr(payload.Ht),
                Use24HourClock: payload.C24,
                TimeZoneId: tz,
                TonightSlateLayout: layout,
                Theme: theme,
                FavoritePlayerIds: (payload.Np ?? []).Where(id => id > 0).Distinct().Take(MaxFavoritePlayers).ToList(),
                FavoriteNhlPlayerIds: (payload.Hp ?? []).Where(id => id > 0).Distinct().Take(MaxFavoritePlayers).ToList(),
                DateFormat: dateFormat);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string? NormalizeAbbr(string? abbr)
    {
        if (string.IsNullOrWhiteSpace(abbr))
            return null;
        var clean = abbr.Trim().ToUpperInvariant();
        return clean.Length <= 8 ? clean : clean[..8];
    }

    private sealed class CookiePayload
    {
        public string? S { get; set; }
        public string? Nt { get; set; }
        public string? Ht { get; set; }
        public bool C24 { get; set; }
        public string? Tz { get; set; }
        public string? Df { get; set; }
        public string? L { get; set; }
        public string? Th { get; set; }
        public int[]? Np { get; set; }
        public int[]? Hp { get; set; }
    }
}
