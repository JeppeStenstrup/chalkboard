namespace Chalkboard.Core.Nhl;

public static class HockeyReferenceUrl
{
    public static string ForPlayerSearch(string playerName) =>
        $"https://www.hockey-reference.com/search/search.fcgi?search={Uri.EscapeDataString(playerName)}";

    public static string ForNhlPlayer(int playerId) =>
        $"https://www.nhl.com/player/{playerId}";
}

public static class NhlSituationFormatter
{
    /// <summary>
    /// NHL situationCode is 4 digits: [awayGoalie][awaySkaters][homeSkaters][homeGoalie], e.g. "1551" = 5v5.
    /// </summary>
    public static string FormatStrength(string? situationCode)
    {
        if (string.IsNullOrWhiteSpace(situationCode) || situationCode.Length != 4)
            return "5v5";

        var awaySkaters = situationCode[1] - '0';
        var homeSkaters = situationCode[2] - '0';
        if (awaySkaters is < 0 or > 6 || homeSkaters is < 0 or > 6)
            return situationCode;

        var emptyNet = situationCode[0] == '0' || situationCode[3] == '0';
        var baseLabel = $"{awaySkaters}v{homeSkaters}";
        return emptyNet ? $"{baseLabel} EN" : baseLabel;
    }

    public static string FormatToi(double? seconds)
    {
        if (seconds is null or <= 0) return "0:00";
        var total = (int)Math.Round(seconds.Value);
        return $"{total / 60}:{total % 60:00}";
    }

    public static string FormatPeriod(int period) => period switch
    {
        1 => "1st",
        2 => "2nd",
        3 => "3rd",
        4 => "OT",
        5 => "SO",
        _ => $"P{period}"
    };
}
