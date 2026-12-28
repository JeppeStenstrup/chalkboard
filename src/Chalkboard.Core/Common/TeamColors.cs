namespace Chalkboard.Core.Common;

/// <summary>
/// Primary, secondary accent, and contrast-safe foreground text colors for a team badge.
/// </summary>
public sealed record TeamColorPalette(string Primary, string Secondary, string Text);

/// <summary>
/// Resolved, theme-adapted, collision-free chart accent colors for a two-team matchup.
/// </summary>
public sealed record MatchupColors(string First, string Second);

/// <summary>
/// Curated official primary and secondary brand hex colors for all 30 NBA and 32 NHL franchises.
/// </summary>
public static class TeamColors
{
    public static readonly TeamColorPalette Default = new("#334155", "#94A3B8", "#FFFFFF");

    private static readonly Dictionary<string, TeamColorPalette> Nba = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ATL"] = new("#E03A3E", "#C1D32F", "#FFFFFF"), // Atlanta Hawks — Torch Red & Volt Green
        ["BKN"] = new("#18181B", "#E4E4E7", "#FFFFFF"), // Brooklyn Nets — Black & White
        ["BOS"] = new("#007A33", "#BA9653", "#FFFFFF"), // Boston Celtics — Celtics Green & Gold
        ["CHA"] = new("#1D1160", "#00788C", "#FFFFFF"), // Charlotte Hornets — Dark Purple & Teal
        ["CHI"] = new("#CE1141", "#111111", "#FFFFFF"), // Chicago Bulls — Bulls Red & Black
        ["CLE"] = new("#860038", "#FDBB30", "#FFFFFF"), // Cleveland Cavaliers — Wine & Gold
        ["DAL"] = new("#00538C", "#B8C4CA", "#FFFFFF"), // Dallas Mavericks — Royal Blue & Silver
        ["DEN"] = new("#0E2240", "#FEC524", "#FFFFFF"), // Denver Nuggets — Midnight Blue & Sunshine Yellow
        ["DET"] = new("#C8102E", "#1D42BA", "#FFFFFF"), // Detroit Pistons — Red & Royal Blue
        ["GSW"] = new("#1D428A", "#FFC72C", "#FFFFFF"), // Golden State Warriors — Warriors Blue & Gold
        ["HOU"] = new("#CE1141", "#C4CED4", "#FFFFFF"), // Houston Rockets — Red & Silver
        ["IND"] = new("#002D62", "#FDBB30", "#FFFFFF"), // Indiana Pacers — Pacers Blue & Gold
        ["LAC"] = new("#1D428A", "#C8102E", "#FFFFFF"), // LA Clippers — Naval Blue & Red
        ["LAL"] = new("#552583", "#FDB927", "#FFFFFF"), // Los Angeles Lakers — Lakers Purple & Gold
        ["MEM"] = new("#5D76A9", "#12173F", "#FFFFFF"), // Memphis Grizzlies — Beale Street Blue & Midnight
        ["MIA"] = new("#98002E", "#F9A01B", "#FFFFFF"), // Miami Heat — Heat Red & Yellow
        ["MIL"] = new("#00471B", "#EEE1C6", "#FFFFFF"), // Milwaukee Bucks — Good Land Green & Cream City Cream
        ["MIN"] = new("#0C2340", "#78BE20", "#FFFFFF"), // Minnesota Timberwolves — Midnight Blue & Aurora Green
        ["NOP"] = new("#0C2340", "#C8102E", "#FFFFFF"), // New Orleans Pelicans — Pelicans Navy & Red
        ["NYK"] = new("#006BB6", "#F58426", "#FFFFFF"), // New York Knicks — Knicks Blue & Orange
        ["OKC"] = new("#007AC1", "#EF3B24", "#FFFFFF"), // Oklahoma City Thunder — Thunder Blue & Sunset
        ["ORL"] = new("#0077C0", "#C4CED4", "#FFFFFF"), // Orlando Magic — Magic Blue & Silver
        ["PHI"] = new("#006BB6", "#ED174C", "#FFFFFF"), // Philadelphia 76ers — Blue & Red
        ["PHX"] = new("#1D1160", "#E56020", "#FFFFFF"), // Phoenix Suns — Purple & Orange
        ["POR"] = new("#E03A3E", "#111111", "#FFFFFF"), // Portland Trail Blazers — Blazers Red & Black
        ["SAC"] = new("#5A2D81", "#63727A", "#FFFFFF"), // Sacramento Kings — Kings Purple & Gray
        ["SAS"] = new("#27272A", "#C4CED4", "#FFFFFF"), // San Antonio Spurs — Black & Silver
        ["TOR"] = new("#CE1141", "#A1A1AA", "#FFFFFF"), // Toronto Raptors — Raptors Red & Silver
        ["UTA"] = new("#002B5C", "#F9A01B", "#FFFFFF"), // Utah Jazz — Jazz Navy & Gold
        ["WAS"] = new("#002B5C", "#E31837", "#FFFFFF"), // Washington Wizards — Navy & Red
    };

    private static readonly Dictionary<string, TeamColorPalette> Nhl = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ANA"] = new("#F47A38", "#B9975B", "#FFFFFF"), // Anaheim Ducks — Ducks Orange & Metallic Gold
        ["ARI"] = new("#8C2633", "#E2D6B5", "#FFFFFF"), // Legacy Arizona Coyotes — Brick Red & Desert Sand
        ["BOS"] = new("#111111", "#FFB81C", "#FFB81C"), // Boston Bruins — Black & Bruins Gold
        ["BUF"] = new("#003087", "#FFB81C", "#FFFFFF"), // Buffalo Sabres — Royal Blue & Gold
        ["CAR"] = new("#CC0000", "#111111", "#FFFFFF"), // Carolina Hurricanes — Hurricanes Red & Black
        ["CBJ"] = new("#002654", "#CE1126", "#FFFFFF"), // Columbus Blue Jackets — Union Blue & Goal Red
        ["CGY"] = new("#D2001C", "#FAAF19", "#FFFFFF"), // Calgary Flames — Flames Red & Yellow
        ["CHI"] = new("#CF0A2C", "#111111", "#FFFFFF"), // Chicago Blackhawks — Blackhawks Red & Black
        ["COL"] = new("#6F263D", "#236192", "#FFFFFF"), // Colorado Avalanche — Burgundy & Steel Blue
        ["DAL"] = new("#006847", "#8F8F8C", "#FFFFFF"), // Dallas Stars — Victory Green & Silver
        ["DET"] = new("#CE1126", "#FFFFFF", "#FFFFFF"), // Detroit Red Wings — Red & White
        ["EDM"] = new("#041E42", "#FF4C00", "#FFFFFF"), // Edmonton Oilers — Navy & Oilers Orange
        ["FLA"] = new("#C8102E", "#B9975B", "#FFFFFF"), // Florida Panthers — Panthers Red & Gold
        ["LAK"] = new("#18181B", "#A2AAAD", "#FFFFFF"), // Los Angeles Kings — Black & Silver
        ["MIN"] = new("#154734", "#A6192E", "#FFFFFF"), // Minnesota Wild — Forest Green & Iron Range Red
        ["MTL"] = new("#AF1E2D", "#192168", "#FFFFFF"), // Montreal Canadiens — Canadiens Red & Blue
        ["NJD"] = new("#CE1126", "#111111", "#FFFFFF"), // New Jersey Devils — Devils Red & Black
        ["NSH"] = new("#FFB81C", "#041E42", "#041E42"), // Nashville Predators — Predators Gold & Navy
        ["NYI"] = new("#00539B", "#F47D30", "#FFFFFF"), // New York Islanders — Royal Blue & Orange
        ["NYR"] = new("#0038A8", "#CE1126", "#FFFFFF"), // New York Rangers — Rangers Blue & Red
        ["OTT"] = new("#C52032", "#C2912C", "#FFFFFF"), // Ottawa Senators — Senators Red & Gold
        ["PHI"] = new("#F74902", "#111111", "#FFFFFF"), // Philadelphia Flyers — Flyers Orange & Black
        ["PIT"] = new("#111111", "#FCB514", "#FCB514"), // Pittsburgh Penguins — Black & Penguins Gold
        ["SEA"] = new("#001628", "#99D9D9", "#FFFFFF"), // Seattle Kraken — Deep Sea Blue & Ice Blue
        ["SJS"] = new("#006D75", "#EA7200", "#FFFFFF"), // San Jose Sharks — Deep Pacific Teal & Orange
        ["STL"] = new("#002F87", "#FCB514", "#FFFFFF"), // St. Louis Blues — Blues Blue & Gold
        ["TBL"] = new("#002868", "#FFFFFF", "#FFFFFF"), // Tampa Bay Lightning — Lightning Blue & White
        ["TOR"] = new("#00205B", "#FFFFFF", "#FFFFFF"), // Toronto Maple Leafs — Leafs Blue & White
        ["UTA"] = new("#18181B", "#69B3E7", "#FFFFFF"), // Utah Mammoth / Hockey Club — Rock Black & Mountain Blue
        ["VAN"] = new("#00205B", "#00843D", "#FFFFFF"), // Vancouver Canucks — Deep Blue & Rink Green
        ["VGK"] = new("#B4975A", "#333F42", "#111827"), // Vegas Golden Knights — Vegas Gold & Steel Gray
        ["WPG"] = new("#041E42", "#AC162C", "#FFFFFF"), // Winnipeg Jets — Polar Night Blue & Aviator Red
        ["WSH"] = new("#C8102E", "#041E42", "#FFFFFF"), // Washington Capitals — Capitals Red & Navy
    };

    public static TeamColorPalette Get(SportKind sport, string? abbreviation)
    {
        if (string.IsNullOrWhiteSpace(abbreviation))
            return Default;

        var key = abbreviation.Trim().ToUpperInvariant();
        var map = sport == SportKind.Nhl ? Nhl : Nba;
        return map.TryGetValue(key, out var palette) ? palette : Default;
    }

    /// <summary>
    /// Resolves two legible, visually distinct chart colors for a matchup in the active theme.
    /// Automatically adapts dark/bright primaries for light or dark backgrounds and falls back
    /// to a team's secondary color if both primaries are too perceptually close.
    /// </summary>
    public static MatchupColors ResolveMatchup(
        SportKind sport,
        string? firstAbbreviation,
        string? secondAbbreviation,
        bool isDark)
    {
        var firstPalette = Get(sport, firstAbbreviation);
        var secondPalette = Get(sport, secondAbbreviation);

        var first = EnsureThemeContrast(firstPalette.Primary, isDark);
        var second = EnsureThemeContrast(secondPalette.Primary, isDark);

        if (AreTooSimilar(first, second))
        {
            var secondAlt = EnsureThemeContrast(secondPalette.Secondary, isDark);
            if (!AreTooSimilar(first, secondAlt))
            {
                second = secondAlt;
            }
            else
            {
                var firstAlt = EnsureThemeContrast(firstPalette.Secondary, isDark);
                if (!AreTooSimilar(firstAlt, second))
                {
                    first = firstAlt;
                }
                else
                {
                    // Last-resort distinct fallback if both primary & secondary collide
                    var fallbackBlue = isDark ? "#60A5FA" : "#2563EB";
                    var fallbackAmber = isDark ? "#F59E0B" : "#D97706";
                    second = AreTooSimilar(first, fallbackBlue) ? fallbackAmber : fallbackBlue;
                }
            }
        }

        return new MatchupColors(first, second);
    }

    private static string EnsureThemeContrast(string hex, bool isDark)
    {
        var (r, g, b) = ParseHex(hex);
        var (h, s, l) = RgbToHsl(r, g, b);

        if (isDark)
        {
            if (s < 0.14)
            {
                // Neutral/black/silver teams (e.g. SAS, BKN, LAK) render as crisp cool silver on dark
                l = Math.Clamp(l, 0.70, 0.80);
            }
            else
            {
                // Lift deep navies, dark greens, and maroons so they pop cleanly on dark surfaces
                if (l < 0.54)
                    l = 0.62;
                else if (l > 0.82)
                    l = 0.80;

                if (s < 0.45)
                    s = Math.Min(0.65, s + 0.18);
            }
        }
        else
        {
            if (s < 0.14)
            {
                // Neutral/black/white/silver teams render as legible charcoal/slate on light
                l = Math.Clamp(l, 0.24, 0.44);
            }
            else
            {
                // Deepen bright yellows/golds/light blues so dots, bars, and text stay crisp on white
                var isYellowBand = h is >= 35.0 and <= 75.0;
                var maxL = isYellowBand ? 0.40 : 0.48;
                if (l > maxL)
                    l = maxL;
                else if (l < 0.18)
                    l = 0.24;
            }
        }

        var (nr, ng, nb) = HslToRgb(h, s, l);
        return $"#{nr:X2}{ng:X2}{nb:X2}";
    }

    private static bool AreTooSimilar(string hexA, string hexB)
    {
        var (r1, g1, b1) = ParseHex(hexA);
        var (r2, g2, b2) = ParseHex(hexB);
        var dr = r1 - r2;
        var dg = g1 - g2;
        var db = b1 - b2;
        // Redmean-weighted perceptual RGB distance
        var dist = Math.Sqrt(2.0 * dr * dr + 4.0 * dg * dg + 3.0 * db * db);
        return dist < 155.0;
    }

    private static (byte R, byte G, byte B) ParseHex(string hex)
    {
        var span = hex.AsSpan().Trim();
        if (span.StartsWith("#"))
            span = span[1..];
        if (span.Length != 6)
            return (51, 65, 85);

        return (
            Convert.ToByte(span[..2].ToString(), 16),
            Convert.ToByte(span[2..4].ToString(), 16),
            Convert.ToByte(span[4..6].ToString(), 16));
    }

    private static (double H, double S, double L) RgbToHsl(byte rByte, byte gByte, byte bByte)
    {
        var r = rByte / 255.0;
        var g = gByte / 255.0;
        var b = bByte / 255.0;

        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) * 0.5;

        if (Math.Abs(max - min) < 1e-6)
            return (0.0, 0.0, l);

        var d = max - min;
        var s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);

        double h;
        if (Math.Abs(max - r) < 1e-6)
            h = (g - b) / d + (g < b ? 6.0 : 0.0);
        else if (Math.Abs(max - g) < 1e-6)
            h = (b - r) / d + 2.0;
        else
            h = (r - g) / d + 4.0;

        return (h * 60.0, s, l);
    }

    private static (byte R, byte G, byte B) HslToRgb(double h, double s, double l)
    {
        if (s <= 1e-6)
        {
            var gray = (byte)Math.Clamp((int)Math.Round(l * 255.0), 0, 255);
            return (gray, gray, gray);
        }

        var q = l < 0.5 ? l * (1.0 + s) : l + s - l * s;
        var p = 2.0 * l - q;
        var hk = h / 360.0;

        static double HueToRgb(double pVal, double qVal, double t)
        {
            if (t < 0.0) t += 1.0;
            if (t > 1.0) t -= 1.0;
            if (t < 1.0 / 6.0) return pVal + (qVal - pVal) * 6.0 * t;
            if (t < 0.5) return qVal;
            if (t < 2.0 / 3.0) return pVal + (qVal - pVal) * (2.0 / 3.0 - t) * 6.0;
            return pVal;
        }

        var r = (byte)Math.Clamp((int)Math.Round(HueToRgb(p, q, hk + 1.0 / 3.0) * 255.0), 0, 255);
        var g = (byte)Math.Clamp((int)Math.Round(HueToRgb(p, q, hk) * 255.0), 0, 255);
        var b = (byte)Math.Clamp((int)Math.Round(HueToRgb(p, q, hk - 1.0 / 3.0) * 255.0), 0, 255);
        return (r, g, b);
    }
}
