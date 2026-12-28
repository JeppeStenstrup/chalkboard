using System.Globalization;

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
            var (_, _, patch) = ParseVersionTuple(Version);
            return patch == 1;
        }
    }

    public bool HasUserEntries => Entries.Any(e => e.IsUserFacing);

    public string FormattedDate =>
        DateOnly.TryParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
            : Date;

    internal static (int Year, int Month, int Patch) ParseVersionTuple(string version)
    {
        var parts = version.Split('.', StringSplitOptions.TrimEntries);
        if (parts.Length == 3
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var month)
            && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var patch))
        {
            return (year, month, patch);
        }

        return (0, 0, 0);
    }
}

public static class ReleaseCatalog
{
    private const string ResourcePrefix = "Chalkboard.Core.releases.";

    private static readonly Lazy<IReadOnlyList<ReleaseNote>> CachedReleases = new(LoadReleases);

    public static IReadOnlyList<ReleaseNote> All => CachedReleases.Value;

    public static ReleaseNote? Latest => All.Count > 0 ? All[0] : null;

    public static ReleaseNote? LatestMonthlyRelease =>
        All.FirstOrDefault(r => r.IsMonthlyRelease && r.HasUserEntries);

    private static IReadOnlyList<ReleaseNote> LoadReleases()
    {
        var assembly = typeof(ReleaseCatalog).Assembly;
        var resourceNames = assembly
            .GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(".md", StringComparison.OrdinalIgnoreCase));

        var releases = new List<ReleaseNote>();

        foreach (var resourceName in resourceNames)
        {
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
                continue;

            using var reader = new StreamReader(stream);
            var content = reader.ReadToEnd();
            var parsed = ParseMarkdownRelease(content);
            if (parsed is not null)
                releases.Add(parsed);
        }

        return releases
            .OrderByDescending(r => ReleaseNote.ParseVersionTuple(r.Version))
            .ToList();
    }

    private static ReleaseNote? ParseMarkdownRelease(string content)
    {
        var lines = content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var idx = 0;
        while (idx < lines.Length && string.IsNullOrWhiteSpace(lines[idx]))
            idx++;

        if (idx < lines.Length && lines[idx].Trim() == "---")
        {
            idx++;
            while (idx < lines.Length && lines[idx].Trim() != "---")
            {
                var line = lines[idx];
                var colon = line.IndexOf(':');
                if (colon > 0)
                {
                    var key = line[..colon].Trim();
                    var val = line[(colon + 1)..].Trim();
                    if (!string.IsNullOrEmpty(key))
                        meta[key] = val;
                }
                idx++;
            }

            if (idx < lines.Length && lines[idx].Trim() == "---")
                idx++;
        }

        if (!meta.TryGetValue("version", out var version) || string.IsNullOrWhiteSpace(version))
            return null;

        var date = meta.GetValueOrDefault("date", string.Empty);
        var title = meta.GetValueOrDefault("title", $"Release v{version}");
        var summary = meta.GetValueOrDefault("summary", string.Empty);
        var stage = meta.TryGetValue("stage", out var rawStage) && !string.IsNullOrWhiteSpace(rawStage)
            ? rawStage
            : null;

        var entries = new List<ReleaseEntry>();
        var currentKind = "new";
        var currentAudience = "user";

        for (; idx < lines.Length; idx++)
        {
            var trimmed = lines[idx].Trim();
            if (string.IsNullOrEmpty(trimmed))
                continue;

            if (trimmed.StartsWith("## ", StringComparison.Ordinal))
            {
                var heading = trimmed[3..].Trim().ToLowerInvariant();
                (currentKind, currentAudience) = heading switch
                {
                    "new" => ("new", "user"),
                    "improved" => ("improved", "user"),
                    "fixed" => ("fixed", "user"),
                    "admin" => ("admin", "admin"),
                    _ => (currentKind, currentAudience)
                };
                continue;
            }

            if (!trimmed.StartsWith("- ", StringComparison.Ordinal))
                continue;

            var bullet = trimmed[2..].Trim();
            var (entryTitle, entryDetail) = ParseBullet(bullet);
            if (!string.IsNullOrWhiteSpace(entryTitle))
            {
                entries.Add(new ReleaseEntry(currentKind, currentAudience, entryTitle, entryDetail));
            }
        }

        return new ReleaseNote(version, date, title, summary, stage, entries);
    }

    private static (string Title, string Detail) ParseBullet(string bullet)
    {
        const string boldPrefix = "**";
        const string separator = "**:";

        if (bullet.StartsWith(boldPrefix, StringComparison.Ordinal))
        {
            var sepIdx = bullet.IndexOf(separator, boldPrefix.Length, StringComparison.Ordinal);
            if (sepIdx > boldPrefix.Length)
            {
                var title = bullet[boldPrefix.Length..sepIdx].Trim();
                var detail = bullet[(sepIdx + separator.Length)..].Trim();
                return (title, detail);
            }
        }

        return (bullet, string.Empty);
    }
}
