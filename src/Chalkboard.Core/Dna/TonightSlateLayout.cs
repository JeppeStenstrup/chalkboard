namespace Chalkboard.Core.Dna;

public enum TonightSlateLayout
{
    FavoriteSpotlight = 0,
    ChronologicalList = 1
}

public static class TonightSlateLayoutExtensions
{
    public static string ToStorageString(this TonightSlateLayout layout) => layout switch
    {
        TonightSlateLayout.ChronologicalList => "ChronologicalList",
        _ => "FavoriteSpotlight"
    };

    public static TonightSlateLayout ParseOrDefault(
        string? value,
        TonightSlateLayout fallback = TonightSlateLayout.FavoriteSpotlight)
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;

        return value.Trim().ToLowerInvariant() switch
        {
            "chronologicallist" or "chronological" or "list" => TonightSlateLayout.ChronologicalList,
            "favoritespotlight" or "spotlight" => TonightSlateLayout.FavoriteSpotlight,
            _ => fallback
        };
    }
}
