using System.Globalization;

namespace Chalkboard.Core.Court;

/// <summary>
/// Coordinate mapping for regulation NHL ice rinks (200 ft x 85 ft).
/// Supports:
/// 1) Full-rink horizontal SVG (viewBox 0 0 840 380) for 10 FPS goal replays and full-ice maps.
///    - Play-by-play coords: x in [-100, +100] ft, y in [-42.5, +42.5] ft (center ice = 0,0).
///    - Sprite replay coords: x in [0, 2400] inches, y in [0, 1020] inches (top-left = 0,0).
/// 2) Offensive half-rink SVG (viewBox 0 0 440 380) for shot charts (normalized to attacking right).
/// </summary>
public static class NhlRinkGeometry
{
    // Full rink: 20px padding around 800x340 ice surface (4 px per foot).
    public const double Padding = 20.0;
    public const double Scale = 4.0;
    public const double IceWidth = 800.0;   // 200 ft * 4
    public const double IceHeight = 340.0;  // 85 ft * 4
    public const double FullViewBoxWidth = IceWidth + (Padding * 2.0);   // 840
    public const double FullViewBoxHeight = IceHeight + (Padding * 2.0); // 380

    // Half rink (offensive zone from center red line x=0 to right boards x=100): 400x340 ice + 20px padding.
    public const double HalfIceWidth = 400.0;
    public const double HalfViewBoxWidth = HalfIceWidth + (Padding * 2.0); // 440
    public const double HalfViewBoxHeight = FullViewBoxHeight;             // 380

    /// <summary>Map PBP rink coordinates (feet, center ice = 0,0) to full-rink SVG coordinates.</summary>
    public static (double X, double Y) ToFullRinkSvg(double xFeet, double yFeet)
    {
        var cx = Math.Clamp(xFeet, -100.0, 100.0);
        var cy = Math.Clamp(yFeet, -42.5, 42.5);
        var svgX = Padding + ((cx + 100.0) * Scale);
        var svgY = Padding + ((42.5 - cy) * Scale);
        return (svgX, svgY);
    }

    /// <summary>Map PBP rink coordinates (feet) normalized to the right offensive half-rink (0..+100 ft).</summary>
    public static (double X, double Y) ToHalfRinkSvg(double xFeet, double yFeet)
    {
        var nx = xFeet < 0 ? -xFeet : xFeet;
        var ny = xFeet < 0 ? -yFeet : yFeet;
        var cx = Math.Clamp(nx, 0.0, 100.0);
        var cy = Math.Clamp(ny, -42.5, 42.5);
        var svgX = Padding + (cx * Scale);
        var svgY = Padding + ((42.5 - cy) * Scale);
        return (svgX, svgY);
    }

    /// <summary>Map NHL EDGE sprite coordinates (inches: 0..2400 x 0..1020) to full-rink SVG coordinates.</summary>
    public static (double X, double Y) SpriteInchesToFullRinkSvg(double xInches, double yInches)
    {
        var cx = Math.Clamp(xInches, 0.0, 2400.0);
        var cy = Math.Clamp(yInches, 0.0, 1020.0);
        var svgX = Padding + (cx / 2400.0 * IceWidth);
        var svgY = Padding + (cy / 1020.0 * IceHeight);
        return (svgX, svgY);
    }

    /// <summary>Distance in feet from the attacking net (goal line at x = +/-89 ft, y = 0).</summary>
    public static double ShotDistanceFeet(double xFeet, double yFeet)
    {
        var nx = Math.Abs(xFeet);
        var dx = 89.0 - nx;
        return Math.Sqrt((dx * dx) + (yFeet * yFeet));
    }

    /// <summary>Classify a shot into hockey danger zones (Slot/Crease, Inner Slot, Mid-Range, Point/Blue Line, Behind Net).</summary>
    public static string ClassifyDangerZone(double xFeet, double yFeet)
    {
        var nx = Math.Abs(xFeet);
        var ay = Math.Abs(yFeet);
        if (nx > 89.0) return "Behind Net";
        var dist = ShotDistanceFeet(xFeet, yFeet);
        if (dist <= 15.0 && ay <= 12.0) return "High-Danger Crease";
        if (dist <= 28.0 && ay <= 16.0) return "Slot";
        if (nx <= 55.0) return "Point / Blue Line";
        return "Perimeter / Wings";
    }

    public static string Fmt(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);
}
