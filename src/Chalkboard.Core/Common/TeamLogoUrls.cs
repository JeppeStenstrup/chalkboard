namespace Chalkboard.Core.Common;

public static class TeamLogoUrls
{
    private static readonly Dictionary<string, int> NbaTeamIdsByAbbreviation = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ATL"] = 1610612737,
        ["BKN"] = 1610612751,
        ["BOS"] = 1610612738,
        ["CHA"] = 1610612766,
        ["CHI"] = 1610612741,
        ["CLE"] = 1610612739,
        ["DAL"] = 1610612742,
        ["DEN"] = 1610612743,
        ["DET"] = 1610612765,
        ["GSW"] = 1610612744,
        ["HOU"] = 1610612745,
        ["IND"] = 1610612754,
        ["LAC"] = 1610612746,
        ["LAL"] = 1610612747,
        ["MEM"] = 1610612763,
        ["MIA"] = 1610612748,
        ["MIL"] = 1610612749,
        ["MIN"] = 1610612750,
        ["NOP"] = 1610612740,
        ["NYK"] = 1610612752,
        ["OKC"] = 1610612760,
        ["ORL"] = 1610612753,
        ["PHI"] = 1610612755,
        ["PHX"] = 1610612756,
        ["POR"] = 1610612757,
        ["SAC"] = 1610612758,
        ["SAS"] = 1610612759,
        ["TOR"] = 1610612761,
        ["UTA"] = 1610612762,
        ["WAS"] = 1610612764
    };

    public static string? ForNba(int? teamId, string? abbreviation = null, string? storedUrl = null)
    {
        if (!string.IsNullOrWhiteSpace(storedUrl))
            return storedUrl.Trim();

        if (teamId is > 0)
            return $"https://cdn.nba.com/logos/nba/{teamId.Value}/primary/L/logo.svg";

        if (!string.IsNullOrWhiteSpace(abbreviation)
            && NbaTeamIdsByAbbreviation.TryGetValue(abbreviation.Trim(), out var mappedId))
        {
            return $"https://cdn.nba.com/logos/nba/{mappedId}/primary/L/logo.svg";
        }

        return null;
    }

    public static string? ForNhl(
        string? abbreviation,
        bool isDark = true,
        string? storedLightUrl = null,
        string? storedDarkUrl = null)
    {
        if (isDark)
        {
            if (!string.IsNullOrWhiteSpace(storedDarkUrl))
                return storedDarkUrl.Trim();
            if (!string.IsNullOrWhiteSpace(storedLightUrl))
                return storedLightUrl.Trim();
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(storedLightUrl))
                return storedLightUrl.Trim();
            if (!string.IsNullOrWhiteSpace(storedDarkUrl))
                return storedDarkUrl.Trim();
        }

        if (string.IsNullOrWhiteSpace(abbreviation))
            return null;

        var abbr = abbreviation.Trim().ToUpperInvariant();
        return isDark
            ? $"https://assets.nhle.com/logos/nhl/svg/{abbr}_dark.svg"
            : $"https://assets.nhle.com/logos/nhl/svg/{abbr}_light.svg";
    }

    public static string? ForTeam(
        SportKind sport,
        string? abbreviation,
        bool isDark = true,
        int? teamId = null,
        string? storedLightUrl = null,
        string? storedDarkUrl = null) =>
        sport == SportKind.Nhl
            ? ForNhl(abbreviation, isDark, storedLightUrl, storedDarkUrl)
            : ForNba(teamId, abbreviation, storedLightUrl);

    /// <summary>
    /// Returns the first-party cached endpoint URL served by Chalkboard.Web (/logos/{sport}/{abbr}.svg),
    /// avoiding third-party CDN hotlinking in the browser.
    /// </summary>
    public static string? ForLocal(SportKind sport, string? abbreviation, bool isDark = true)
    {
        if (string.IsNullOrWhiteSpace(abbreviation))
            return null;

        var abbr = abbreviation.Trim().ToUpperInvariant();
        if (sport == SportKind.Nhl)
            return $"/logos/nhl/{abbr}.svg?theme={(isDark ? "dark" : "light")}";

        return NbaTeamIdsByAbbreviation.ContainsKey(abbr)
            ? $"/logos/nba/{abbr}.svg"
            : null;
    }
}
