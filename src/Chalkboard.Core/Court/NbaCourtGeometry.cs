using System.Globalization;

namespace Chalkboard.Core.Court;

/// <summary>
/// Converts regulation NBA ShotChartDetail coordinates (tenths of a foot, rim at (0,0),
/// x in [-250, 250], y in [-48, 422]) into SVG viewBox coordinates (0..540 x 0..500)
/// with the basket at the top of the half-court.
/// </summary>
public static class NbaCourtGeometry
{
    public const double ViewBoxWidth = 540.0;
    public const double ViewBoxHeight = 500.0;

    public const double MarginX = 20.0;
    public const double MarginY = 20.0;

    public const double CourtWidth = 500.0;   // 50 ft
    public const double CourtLength = 470.0;  // 47 ft (half court)

    public const double BaselineNbaY = -48.0; // ~4.75 ft behind rim center
    public const double HalfCourtNbaY = 422.0;

    public const double RimSvgX = MarginX + (CourtWidth / 2.0); // 270
    public const double RimSvgY = MarginY - BaselineNbaY;       // 68

    public static (double X, double Y) ToSvg(double nbaX, double nbaY)
    {
        var clampedX = Math.Clamp(nbaX, -250.0, 250.0);
        var clampedY = Math.Clamp(nbaY, BaselineNbaY, HalfCourtNbaY);
        return (RimSvgX + clampedX, RimSvgY + clampedY);
    }

    public static string Fmt(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>
    /// Shortens a line segment by <paramref name="startInset"/> at the start and <paramref name="endInset"/> at the end
    /// so arrows start/end cleanly at player circle edges rather than centers.
    /// </summary>
    public static (double X1, double Y1, double X2, double Y2) TrimSegment(
        double x1,
        double y1,
        double x2,
        double y2,
        double startInset = 18.0,
        double endInset = 20.0)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length <= startInset + endInset + 1.0)
        {
            return (x1, y1, x2, y2);
        }

        var ux = dx / length;
        var uy = dy / length;
        return (
            x1 + (ux * startInset),
            y1 + (uy * startInset),
            x2 - (ux * endInset),
            y2 - (uy * endInset));
    }

    /// <summary>
    /// Computes the perpendicular T-bar endpoints at the end of a screen line.
    /// </summary>
    public static (double Tx1, double Ty1, double Tx2, double Ty2) ComputeScreenBar(
        double x1,
        double y1,
        double x2,
        double y2,
        double halfWidth = 10.0)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length < 0.001)
        {
            return (x2 - halfWidth, y2, x2 + halfWidth, y2);
        }

        // Perpendicular unit vector
        var px = -dy / length;
        var py = dx / length;
        return (
            x2 - (px * halfWidth),
            y2 - (py * halfWidth),
            x2 + (px * halfWidth),
            y2 + (py * halfWidth));
    }

    /// <summary>
    /// Builds an SVG quadratic-bezier wavy path representing a dribble path between two points.
    /// </summary>
    public static string BuildDribblePath(double x1, double y1, double x2, double y2, double amplitude = 5.5)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length < 12.0)
        {
            return $"M {Fmt(x1)} {Fmt(y1)} L {Fmt(x2)} {Fmt(y2)}";
        }

        var waves = Math.Max(3, (int)Math.Round(length / 16.0));
        var ux = dx / length;
        var uy = dy / length;
        var px = -uy;
        var py = ux;
        var step = length / waves;

        var parts = new List<string>(waves + 1) { $"M {Fmt(x1)} {Fmt(y1)}" };
        for (var i = 0; i < waves; i++)
        {
            var midDist = (i + 0.5) * step;
            var endDist = (i + 1.0) * step;
            var sign = (i % 2 == 0) ? 1.0 : -1.0;

            var cx = x1 + (ux * midDist) + (px * amplitude * sign);
            var cy = y1 + (uy * midDist) + (py * amplitude * sign);
            var ex = x1 + (ux * endDist);
            var ey = y1 + (uy * endDist);
            parts.Add($"Q {Fmt(cx)} {Fmt(cy)} {Fmt(ex)} {Fmt(ey)}");
        }

        return string.Join(' ', parts);
    }
}
