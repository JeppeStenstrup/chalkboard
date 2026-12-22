using System.Globalization;

namespace Chalkboard.Core.Nba;

public static class NbaUnitFormatter
{
    private const double CmPerInch = 2.54;
    private const double KgPerPound = 0.45359237;

    /// <summary>
    /// Formats an NBA height string like "6-2" into SI with US units in parentheses, e.g. "188 cm (6'2\")".
    /// </summary>
    public static string FormatHeightSi(string? imperialHeight)
    {
        if (string.IsNullOrWhiteSpace(imperialHeight))
        {
            return "—";
        }

        var trimmed = imperialHeight.Trim();
        var parts = trimmed.Split(['-', '\''], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var feet)
            && int.TryParse(parts[1].TrimEnd('"'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var inches)
            && feet > 0
            && inches is >= 0 and < 12)
        {
            var cm = (int)Math.Round((feet * 12 + inches) * CmPerInch, MidpointRounding.AwayFromZero);
            return $"{cm} cm ({feet}'{inches}\")";
        }

        return trimmed;
    }

    /// <summary>
    /// Formats an NBA weight string in pounds like "190" into SI with US units in parentheses, e.g. "86 kg (190 lb)".
    /// </summary>
    public static string FormatWeightSi(string? poundsText)
    {
        if (string.IsNullOrWhiteSpace(poundsText))
        {
            return "—";
        }

        var trimmed = poundsText.Trim();
        var cleaned = trimmed.Replace("lbs", "", StringComparison.OrdinalIgnoreCase)
            .Replace("lb", "", StringComparison.OrdinalIgnoreCase)
            .Trim();

        if (double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out var lbs) && lbs > 0)
        {
            var kg = (int)Math.Round(lbs * KgPerPound, MidpointRounding.AwayFromZero);
            return $"{kg} kg ({lbs:0} lb)";
        }

        return trimmed;
    }
}
