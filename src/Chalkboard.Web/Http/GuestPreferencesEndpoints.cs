using System.Globalization;
using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Core.Nba;

namespace Chalkboard.Web.Http;

public static class GuestPreferencesEndpoints
{
    public const string CookieName = "Weakside.GuestPrefs";

    public static IEndpointRouteBuilder MapGuestPreferencesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/preferences/guest", async (HttpContext ctx) =>
        {
            var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
            var safeReturnUrl = AuthEndpoints.GetSafeReturnUrl(form["returnUrl"].ToString());

            var favSport = Enum.TryParse<SportKind>(form["favoriteSport"].ToString(), ignoreCase: true, out var parsedSport)
                ? parsedSport
                : SportKind.Nba;

            var layout = Enum.TryParse<TonightSlateLayout>(form["tonightSlateLayout"].ToString(), ignoreCase: true, out var parsedLayout)
                ? parsedLayout
                : TonightSlateLayout.FavoriteSpotlight;

            var theme = Enum.TryParse<ThemeMode>(form["theme"].ToString(), ignoreCase: true, out var parsedTheme)
                ? parsedTheme
                : ThemeMode.Dark;

            var use24Hour = string.Equals(form["use24HourClock"].ToString(), "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(form["use24HourClock"].ToString(), "24", StringComparison.OrdinalIgnoreCase);

            var tz = form["timeZoneId"].ToString().Trim();
            if (string.IsNullOrWhiteSpace(tz))
                tz = GameTimeFormatter.DefaultTimeZoneId;

            var dateFormat = DateFormatPreferenceExtensions.ParseOrDefault(form["dateFormat"].ToString());

            var nbaTeam = NormalizeTeam(form["favoriteTeam"].ToString());
            var nhlTeam = NormalizeTeam(form["favoriteNhlTeam"].ToString());
            var nbaPlayers = ParseIdList(form["favoritePlayerIds"].ToString());
            var nhlPlayers = ParseIdList(form["favoriteNhlPlayerIds"].ToString());

            var dto = new GuestPreferencesDto(
                FavoriteSport: favSport,
                FavoriteTeamAbbreviation: nbaTeam,
                FavoriteNhlTeamAbbreviation: nhlTeam,
                Use24HourClock: use24Hour,
                TimeZoneId: tz,
                TonightSlateLayout: layout,
                Theme: theme,
                FavoritePlayerIds: nbaPlayers,
                FavoriteNhlPlayerIds: nhlPlayers,
                DateFormat: dateFormat);

            WriteCookie(ctx, dto);
            return Results.LocalRedirect(safeReturnUrl);
        }).DisableAntiforgery();

        endpoints.MapPost("/preferences/guest/quick", async (HttpContext ctx) =>
        {
            var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
            var safeReturnUrl = AuthEndpoints.GetSafeReturnUrl(form["returnUrl"].ToString());

            var existing = GuestPreferencesCodec.TryDecode(ctx.Request.Cookies[CookieName], out var decoded) && decoded is not null
                ? decoded
                : new GuestPreferencesDto();

            var nextTheme = existing.Theme;
            if (Enum.TryParse<ThemeMode>(form["theme"].ToString(), ignoreCase: true, out var parsedTheme))
                nextTheme = parsedTheme;

            var nextSport = existing.FavoriteSport;
            if (Enum.TryParse<SportKind>(form["sport"].ToString(), ignoreCase: true, out var parsedSport))
                nextSport = parsedSport;

            var nextUse24Hour = existing.Use24HourClock;
            if (bool.TryParse(form["use24HourClock"].ToString(), out var parsed24h))
                nextUse24Hour = parsed24h;

            WriteCookie(ctx, existing with { Theme = nextTheme, FavoriteSport = nextSport, Use24HourClock = nextUse24Hour });
            return Results.LocalRedirect(safeReturnUrl);
        }).DisableAntiforgery();

        endpoints.MapPost("/preferences/guest/reset", async (HttpContext ctx) =>
        {
            var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
            var safeReturnUrl = AuthEndpoints.GetSafeReturnUrl(form["returnUrl"].ToString());
            ctx.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });
            return Results.LocalRedirect(safeReturnUrl);
        }).DisableAntiforgery();

        return endpoints;
    }

    private static void WriteCookie(HttpContext ctx, GuestPreferencesDto dto)
    {
        var encoded = GuestPreferencesCodec.Encode(dto);
        ctx.Response.Cookies.Append(
            CookieName,
            encoded,
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = ctx.Request.IsHttps,
                Expires = DateTimeOffset.UtcNow.AddDays(365),
                IsEssential = true,
                Path = "/"
            });
    }

    private static string? NormalizeTeam(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        var clean = raw.Trim().ToUpperInvariant();
        return clean.Length <= 8 ? clean : clean[..8];
    }

    private static List<int> ParseIdList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return [];

        var ids = new List<int>();
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) && id > 0)
                ids.Add(id);
        }
        return ids.Distinct().Take(25).ToList();
    }
}
