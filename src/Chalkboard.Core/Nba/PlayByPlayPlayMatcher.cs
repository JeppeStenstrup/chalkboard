using System.Text.RegularExpressions;

namespace Chalkboard.Core.Nba;

public sealed record PlayMatchSuggestion(
    string PlaySlug,
    string Confidence,
    string Reason);

public static partial class PlayByPlayPlayMatcher
{
    [GeneratedRegex(@"PT(?:(?<m>\d+)M)?(?:(?<s>\d+(?:\.\d+)?)S)?", RegexOptions.IgnoreCase)]
    private static partial Regex IsoClockRegex();

    public static PlayMatchSuggestion? MatchEvent(
        string actionType,
        string? subType,
        string description,
        int? xLegacy,
        int? yLegacy)
    {
        var text = $"{actionType} {subType} {description}".Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var lower = text.ToLowerInvariant();
        var isAssisted = lower.Contains("ast)") || lower.Contains("assist");
        var isThree = lower.Contains("3pt") || lower.Contains("3-pt") || string.Equals(actionType, "3pt", StringComparison.OrdinalIgnoreCase);
        var isCorner = xLegacy.HasValue && yLegacy.HasValue && Math.Abs(xLegacy.Value) >= 210 && yLegacy.Value <= 95;

        // 1. Transition / Fast Break
        if (lower.Contains("fast break") || lower.Contains("running "))
        {
            return lower.Contains("dunk") || lower.Contains("layup") || lower.Contains("alley oop")
                ? new PlayMatchSuggestion("hit-ahead-rim-run", "Auto-Matched", "Transition rim finish → Hit-Ahead Rim Run")
                : new PlayMatchSuggestion("double-drag-transition", "Auto-Matched", "Early-clock transition pull-up/3PT → Double Drag Early Offense");
        }

        // 2. Alley-Oop / Roll finishes
        if (lower.Contains("alley oop"))
        {
            return new PlayMatchSuggestion("spain-pnr", "Auto-Matched", "Lob / alley-oop rim finish → Spain Pick-and-Roll");
        }

        // 3. Cutting finishes
        if (lower.Contains("cutting") || lower.Contains("backdoor") || lower.Contains("finger roll"))
        {
            return new PlayMatchSuggestion("five-out-split-cut", "Auto-Matched", "Off-ball cut to the rim → 5-Out Split Cut");
        }

        // 4. Post-Up / Hook / Turnaround / Fadeaway in the paint
        if (lower.Contains("hook") || lower.Contains("turnaround") || lower.Contains("post"))
        {
            return yLegacy is > 110
                ? new PlayMatchSuggestion("elbow-post-hub", "Auto-Matched", "High-post / elbow face-up action → Elbow Post Hub")
                : new PlayMatchSuggestion("low-post-split", "Auto-Matched", "Low-block post touch / turnaround → Low-Post Split Action");
        }

        // 5. Assisted Corner 3 → Hammer
        if (isThree && isCorner && isAssisted)
        {
            return new PlayMatchSuggestion("hammer", "Auto-Matched", "Assisted corner 3-pointer → Hammer baseline screen");
        }

        // 6. Assisted Above-the-Break 3 → Ghost Screen / Pick-and-Pop / Floppy
        if (isThree && isAssisted)
        {
            if (lower.Contains("pullup") || lower.Contains("step back"))
            {
                return new PlayMatchSuggestion("zoom-chicago", "Auto-Matched", "Rhythm perimeter 3 off action → Zoom / Chicago DHO");
            }

            return yLegacy is > 210
                ? new PlayMatchSuggestion("empty-corner-pick-and-pop", "Auto-Matched", "Assisted above-the-break 3 → Empty-Corner Pick-and-Pop")
                : new PlayMatchSuggestion("floppy", "Auto-Matched", "Assisted catch-and-shoot wing 3 → Floppy off-screen");
        }

        // 7. Unassisted Step-Back / Fadeaway / Isolation 3 or mid-range
        if (lower.Contains("step back") || lower.Contains("fadeaway"))
        {
            return isThree
                ? new PlayMatchSuggestion("five-out-switch-hunt", "Auto-Matched", "Unassisted step-back 3 → 5-Out Switch-Hunt ISO")
                : new PlayMatchSuggestion("empty-side-iso", "Auto-Matched", "Step-back / fadeaway creation → Empty-Side Clear-Out ISO");
        }

        // 8. Pull-Up Jump Shot (PnR Ball Handler)
        if (lower.Contains("pullup"))
        {
            return new PlayMatchSuggestion("high-pnr-coverages", "Auto-Matched", "Off-the-dribble pull-up jumper → High Pick-and-Roll");
        }

        // 9. Driving Layup / Floater / Dunk
        if (lower.Contains("driving") || lower.Contains("floating"))
        {
            return isAssisted
                ? new PlayMatchSuggestion("pistol-21-series", "Auto-Matched", "Downhill catch-and-attack drive → Pistol (21) Series")
                : new PlayMatchSuggestion("empty-side-iso", "Auto-Matched", "Unassisted downhill drive → Empty-Side Clear-Out ISO");
        }

        // 10. Generic Field Goal fallback
        if (string.Equals(actionType, "2pt", StringComparison.OrdinalIgnoreCase)
            || string.Equals(actionType, "3pt", StringComparison.OrdinalIgnoreCase))
        {
            return isThree
                ? new PlayMatchSuggestion("ghost-screen-pop", "Auto-Matched", "Perimeter 3-point attempt → Ghost Screen Pop")
                : new PlayMatchSuggestion("horns-twist", "Auto-Matched", "Half-court 2-point action → Horns");
        }

        return null;
    }

    public static string FormatPeriod(int period) => period switch
    {
        <= 0 => "Q1",
        <= 4 => $"Q{period}",
        _ => $"OT{period - 4}"
    };

    public static string FormatClock(string? rawClock)
    {
        if (string.IsNullOrWhiteSpace(rawClock))
        {
            return "00:00";
        }

        var match = IsoClockRegex().Match(rawClock);
        if (match.Success)
        {
            var mins = match.Groups["m"].Success ? int.Parse(match.Groups["m"].Value) : 0;
            var secs = match.Groups["s"].Success ? (int)Math.Floor(double.Parse(match.Groups["s"].Value, System.Globalization.CultureInfo.InvariantCulture)) : 0;
            return $"{mins:00}:{secs:00}";
        }

        return rawClock.Trim();
    }

    public static string FormatInGameTimestamp(int period, string? rawClock) =>
        $"{FormatPeriod(period)} • {FormatClock(rawClock)}";

    public static string FormatVideoLookupCue(
        string gameDate,
        string? awayAbbr,
        string? homeAbbr,
        int period,
        string? rawClock,
        int scoreAway,
        int scoreHome,
        int actionNumber)
    {
        var matchup = $"{awayAbbr ?? "AWAY"} @ {homeAbbr ?? "HOME"}";
        return $"{gameDate} {matchup} — {FormatPeriod(period)} {FormatClock(rawClock)} ({awayAbbr} {scoreAway}–{scoreHome} {homeAbbr}, Event #{actionNumber})";
    }

    public static string BuildNbaPlayByPlayUrl(string gameId, int period)
    {
        if (string.IsNullOrWhiteSpace(gameId))
        {
            return "https://www.nba.com/games";
        }

        var periodQuery = FormatPeriod(period);
        return $"https://www.nba.com/game/{Uri.EscapeDataString(gameId)}/play-by-play?period={periodQuery}";
    }
}
