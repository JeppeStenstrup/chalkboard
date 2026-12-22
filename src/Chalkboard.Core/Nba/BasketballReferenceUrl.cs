namespace Chalkboard.Core.Nba;

public static class BasketballReferenceUrl
{
    /// <summary>
    /// Returns a Basketball-Reference search URL for the player, which automatically
    /// redirects to the exact player profile when unique and falls back cleanly to
    /// disambiguation when multiple players share a name.
    /// </summary>
    public static string ForPlayer(string? playerName)
    {
        if (string.IsNullOrWhiteSpace(playerName))
        {
            return "https://www.basketball-reference.com/players/";
        }

        return $"https://www.basketball-reference.com/search/search.fcgi?search={Uri.EscapeDataString(playerName.Trim())}";
    }
}
