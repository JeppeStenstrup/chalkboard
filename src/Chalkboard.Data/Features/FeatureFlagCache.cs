using System.Collections.Concurrent;
using Chalkboard.Core.Features;

namespace Chalkboard.Data.Features;

/// <summary>
/// Thread-safe singleton cache for hierarchical feature flags (group-level and feature-level).
/// </summary>
public sealed class FeatureFlagCache
{
    private readonly ConcurrentDictionary<string, bool> _flags = new(StringComparer.OrdinalIgnoreCase);

    public FeatureFlagCache()
    {
        foreach (var key in FeatureCatalog.AllKeys)
        {
            _flags[key] = FeatureCatalog.TryGetFeature(key, out var def) && def is not null
                ? def.DefaultEnabled
                : true;
        }
    }

    public bool IsInitialized { get; private set; }

    public event Action? OnChanged;

    public void ReplaceAll(IReadOnlyDictionary<string, bool> values)
    {
        foreach (var key in FeatureCatalog.AllKeys)
        {
            var fallback = FeatureCatalog.TryGetFeature(key, out var def) && def is not null
                ? def.DefaultEnabled
                : true;
            _flags[key] = values.TryGetValue(key, out var enabled) ? enabled : fallback;
        }

        IsInitialized = true;
        OnChanged?.Invoke();
    }

    public void Set(string key, bool isEnabled)
    {
        _flags[key] = isEnabled;
        IsInitialized = true;
        OnChanged?.Invoke();
    }

    public bool IsGroupEnabled(string groupKey) =>
        _flags.TryGetValue(groupKey, out var enabled) ? enabled : true;

    public bool IsRawEnabled(string key) =>
        _flags.TryGetValue(key, out var enabled) ? enabled : true;

    public bool IsFeatureEnabled(string featureKey)
    {
        if (!FeatureCatalog.TryGetFeature(featureKey, out var def) || def is null)
            return true;

        return IsGroupEnabled(def.GroupKey) && IsRawEnabled(def.Key);
    }

    public bool IsNhlEnabledForUsers() => IsFeatureEnabled(FeatureKeys.SportNhl);

    public bool IsGroupVisibleToUsers(string groupKey, bool isNba)
    {
        if (!IsGroupEnabled(groupKey))
            return false;

        return FeatureCatalog.GetFeaturesInGroup(groupKey)
            .Any(f => (isNba || !f.NbaOnly) && IsFeatureEnabled(f.Key));
    }

    public bool IsPathEnabled(string? relativePath)
    {
        var keys = FeatureCatalog.ResolveFeatureKeysForPath(relativePath);
        if (keys.Count == 0)
            return true;

        return keys.Any(IsFeatureEnabled);
    }

    public string? GetDisabledLabelForPath(string? relativePath)
    {
        var keys = FeatureCatalog.ResolveFeatureKeysForPath(relativePath);
        if (keys.Count == 0 || keys.Any(IsFeatureEnabled))
            return null;

        var labels = new List<string>();
        foreach (var key in keys)
        {
            if (!FeatureCatalog.TryGetFeature(key, out var feat) || feat is null)
                continue;

            if (!IsGroupEnabled(feat.GroupKey) && FeatureCatalog.TryGetGroup(feat.GroupKey, out var grp) && grp is not null)
            {
                labels.Add($"{feat.Label} ({grp.Label} group)");
            }
            else
            {
                labels.Add(feat.Label);
            }
        }

        return labels.Count > 0 ? string.Join(" / ", labels) : null;
    }

    public string GetFirstEnabledHref(bool isNba)
    {
        foreach (var group in FeatureCatalog.Groups.OrderBy(g => g.SortOrder))
        {
            if (!IsGroupEnabled(group.Key))
                continue;

            foreach (var feat in FeatureCatalog.GetFeaturesInGroup(group.Key))
            {
                if (!isNba && feat.NbaOnly)
                    continue;

                if (IsFeatureEnabled(feat.Key))
                    return feat.DefaultHref;
            }
        }

        return "/settings";
    }
}
