using Chalkboard.Core.Common;
using Chalkboard.Core.Features;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Features;

public sealed class FeatureFlagService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    FeatureFlagCache cache)
{
    public async Task EnsureSeededAndWarmCacheAsync(CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var existing = await dbContext.FeatureFlags.ToListAsync(cancellationToken);
        var byKey = existing.ToDictionary(x => x.Key, StringComparer.OrdinalIgnoreCase);

        var now = DateTime.UtcNow;
        var added = false;

        foreach (var key in FeatureCatalog.AllKeys)
        {
            if (!byKey.ContainsKey(key))
            {
                var defaultEnabled = FeatureCatalog.TryGetFeature(key, out var def) && def is not null
                    ? def.DefaultEnabled
                    : true;
                var entity = new FeatureFlagEntity
                {
                    Key = key,
                    IsEnabled = defaultEnabled,
                    UpdatedUtc = now
                };
                dbContext.FeatureFlags.Add(entity);
                byKey[key] = entity;
                added = true;
            }
        }

        if (added)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var map = byKey.ToDictionary(kv => kv.Key, kv => kv.Value.IsEnabled, StringComparer.OrdinalIgnoreCase);
        cache.ReplaceAll(map);
    }

    public async Task<Result<IReadOnlyList<FeatureGroupAdminDto>>> GetAdminGroupsAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureSeededAndWarmCacheAsync(cancellationToken);

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var rows = await dbContext.FeatureFlags
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Key, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var groups = new List<FeatureGroupAdminDto>(FeatureCatalog.Groups.Count);
        foreach (var grp in FeatureCatalog.Groups.OrderBy(g => g.SortOrder))
        {
            rows.TryGetValue(grp.Key, out var grpEntity);
            var grpEnabled = grpEntity?.IsEnabled ?? true;

            var features = FeatureCatalog.GetFeaturesInGroup(grp.Key)
                .Select(f =>
                {
                    rows.TryGetValue(f.Key, out var featEntity);
                    var rawEnabled = featEntity?.IsEnabled ?? true;
                    return new FeatureFlagAdminRow(
                        Key: f.Key,
                        Label: f.Label,
                        Description: f.Description,
                        DefaultHref: f.DefaultHref,
                        RawEnabled: rawEnabled,
                        EffectiveEnabled: grpEnabled && rawEnabled,
                        MutedByGroup: !grpEnabled && rawEnabled,
                        UpdatedUtc: featEntity?.UpdatedUtc,
                        UpdatedByUsername: featEntity?.UpdatedByUsername);
                })
                .ToList();

            groups.Add(new FeatureGroupAdminDto(
                GroupKey: grp.Key,
                Label: grp.Label,
                Description: grp.Description,
                IsEnabled: grpEnabled,
                UpdatedUtc: grpEntity?.UpdatedUtc,
                UpdatedByUsername: grpEntity?.UpdatedByUsername,
                Features: features));
        }

        return Result.Success<IReadOnlyList<FeatureGroupAdminDto>>(groups);
    }

    public async Task<Result> SetFlagAsync(
        string key,
        bool isEnabled,
        string? updatedByUsername,
        CancellationToken cancellationToken = default)
    {
        if (!FeatureCatalog.IsValidKey(key))
        {
            return Result.Failure(
                Error.BadRequest("FeatureFlag.InvalidKey", $"Unknown feature flag key '{key}'."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var entity = await dbContext.FeatureFlags
            .FirstOrDefaultAsync(x => x.Key == key, cancellationToken);

        if (entity is null)
        {
            entity = new FeatureFlagEntity
            {
                Key = key,
                IsEnabled = isEnabled,
                UpdatedUtc = now,
                UpdatedByUsername = updatedByUsername
            };
            dbContext.FeatureFlags.Add(entity);
        }
        else
        {
            entity.IsEnabled = isEnabled;
            entity.UpdatedUtc = now;
            entity.UpdatedByUsername = updatedByUsername;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Set(key, isEnabled);

        return Result.Success();
    }

    public async Task<Result> SetAllFlagsAsync(
        bool isEnabled,
        string? updatedByUsername,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var existing = await dbContext.FeatureFlags
            .ToDictionaryAsync(x => x.Key, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var now = DateTime.UtcNow;
        var map = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        foreach (var key in FeatureCatalog.AllKeys)
        {
            if (existing.TryGetValue(key, out var entity))
            {
                entity.IsEnabled = isEnabled;
                entity.UpdatedUtc = now;
                entity.UpdatedByUsername = updatedByUsername;
            }
            else
            {
                dbContext.FeatureFlags.Add(new FeatureFlagEntity
                {
                    Key = key,
                    IsEnabled = isEnabled,
                    UpdatedUtc = now,
                    UpdatedByUsername = updatedByUsername
                });
            }

            map[key] = isEnabled;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.ReplaceAll(map);

        return Result.Success();
    }
}
