using System.Globalization;
using System.Text.Json;

namespace Chalkboard.Core.Common;

public sealed record ReleaseEntry(
    string Kind,
    string Audience,
    string Title,
    string Detail,
    string? Sport = null)
{
    public bool IsUserFacing =>
        string.Equals(Audience, "user", StringComparison.OrdinalIgnoreCase);

    public bool IsAdminOnly => !IsUserFacing;
}

public sealed record ReleaseNote(
    string Version,
    string Date,
    string Title,
    string Summary,
    string? Stage,
    IReadOnlyList<ReleaseEntry> Entries)
{
    public string DisplayVersion => $"v{Version}";

    public bool IsMonthlyRelease
    {
        get
        {
            var parts = Version.Split('.', StringSplitOptions.TrimEntries);
            return parts.Length == 3
                && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var patch)
                && patch == 1;
        }
    }

    public bool HasUserEntries => Entries.Any(e => e.IsUserFacing);

    public string FormattedDate =>
        DateOnly.TryParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
            : Date;
}

public static class ReleaseCatalog
{
    private const string ResourceName = "Chalkboard.Core.releases.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly Lazy<IReadOnlyList<ReleaseNote>> CachedReleases = new(LoadReleases);

    public static IReadOnlyList<ReleaseNote> All => CachedReleases.Value;

    public static ReleaseNote? Latest => All.Count > 0 ? All[0] : null;

    public static ReleaseNote? LatestMonthlyRelease =>
        All.FirstOrDefault(r => r.IsMonthlyRelease && r.HasUserEntries);

    private static IReadOnlyList<ReleaseNote> LoadReleases()
    {
        using var stream = typeof(ReleaseCatalog).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
            return [];

        var parsed = JsonSerializer.Deserialize<List<ReleaseNote>>(stream, JsonOptions);
        return parsed is { Count: > 0 } ? parsed : [];
    }
}
