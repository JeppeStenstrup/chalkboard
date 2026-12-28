using Chalkboard.Core.Common;
using Chalkboard.Core.Features;
using Chalkboard.Core.Sources;
using Chalkboard.Data;
using Chalkboard.Data.Features;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Application.Features.Sources;

public sealed record DataSourceStatusVm(
    DataSourceEntry Entry,
    DateTime? LastSyncedUtc,
    bool IsEnabledForUsers);

public sealed record MethodologyItemVm(
    MethodologyEntry Entry,
    bool IsEnabledForUsers);

public sealed record DataSourcesPageVm(
    IReadOnlyList<DataSourceStatusVm> Sources,
    IReadOnlyList<MethodologyItemVm> Methodologies,
    bool NhlEnabledForUsers,
    DateTime? NbaLastSuccessUtc,
    DateTime? NhlLastSuccessUtc);

public sealed record GetDataSourcesPageQuery(bool IncludeDisabledForAdmin = false)
    : IQuery<Result<DataSourcesPageVm>>;

public sealed class GetDataSourcesPageQueryHandler(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    FeatureFlagCache featureFlags)
    : IQueryHandler<GetDataSourcesPageQuery, Result<DataSourcesPageVm>>
{
    public async ValueTask<Result<DataSourcesPageVm>> Handle(
        GetDataSourcesPageQuery query,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var fileRows = await dbContext.IngestedFiles
            .AsNoTracking()
            .Select(f => new { f.RelativePath, f.Dataset, f.IngestedUtc })
            .ToListAsync(cancellationToken);

        var latestBySportAndDataset = new Dictionary<(SportKind Sport, string Dataset), DateTime>();
        foreach (var row in fileRows)
        {
            var sport = row.RelativePath.StartsWith("nhl/", StringComparison.OrdinalIgnoreCase)
                ? SportKind.Nhl
                : SportKind.Nba;
            var key = (sport, row.Dataset.ToLowerInvariant());
            if (!latestBySportAndDataset.TryGetValue(key, out var existing) || row.IngestedUtc > existing)
            {
                latestBySportAndDataset[key] = row.IngestedUtc;
            }
        }

        var scheduleStates = await dbContext.ScraperScheduleStates
            .AsNoTracking()
            .Select(s => new { s.Sport, s.LastSuccessUtc })
            .ToListAsync(cancellationToken);

        var nbaLastSuccess = scheduleStates
            .FirstOrDefault(s => string.Equals(s.Sport, "NBA", StringComparison.OrdinalIgnoreCase))
            ?.LastSuccessUtc;
        var nhlLastSuccess = scheduleStates
            .FirstOrDefault(s => string.Equals(s.Sport, "NHL", StringComparison.OrdinalIgnoreCase))
            ?.LastSuccessUtc;

        var nhlEnabledForUsers = featureFlags.IsNhlEnabledForUsers();

        var visibleSources = new List<DataSourceStatusVm>();
        foreach (var entry in DataSourceCatalog.Sources)
        {
            var sportEnabled = entry.Sport != SportKind.Nhl || nhlEnabledForUsers;
            var anyFeatureEnabled = entry.RequiredAnyFeatureKeys.Count == 0
                || entry.RequiredAnyFeatureKeys.Any(featureFlags.IsFeatureEnabled);
            var isEnabledForUsers = sportEnabled && anyFeatureEnabled;

            if (!isEnabledForUsers && !query.IncludeDisabledForAdmin)
                continue;

            DateTime? latestSynced = null;
            foreach (var dsKey in entry.DatasetKeys)
            {
                if (latestBySportAndDataset.TryGetValue((entry.Sport, dsKey.ToLowerInvariant()), out var ts)
                    && (latestSynced is null || ts > latestSynced.Value))
                {
                    latestSynced = ts;
                }
            }

            visibleSources.Add(new DataSourceStatusVm(entry, latestSynced, isEnabledForUsers));
        }

        var visibleMethodologies = new List<MethodologyItemVm>();
        foreach (var entry in DataSourceCatalog.Methodologies)
        {
            var isEnabledForUsers = entry.RequiredAnyFeatureKeys.Count == 0
                || entry.RequiredAnyFeatureKeys.Any(featureFlags.IsFeatureEnabled);

            if (!isEnabledForUsers && !query.IncludeDisabledForAdmin)
                continue;

            visibleMethodologies.Add(new MethodologyItemVm(entry, isEnabledForUsers));
        }

        return Result.Success(new DataSourcesPageVm(
            Sources: visibleSources,
            Methodologies: visibleMethodologies,
            NhlEnabledForUsers: nhlEnabledForUsers,
            NbaLastSuccessUtc: nbaLastSuccess,
            NhlLastSuccessUtc: nhlLastSuccess));
    }
}
