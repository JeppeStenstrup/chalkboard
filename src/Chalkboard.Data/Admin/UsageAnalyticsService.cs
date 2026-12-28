using System.Globalization;
using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Admin;

public sealed class UsageAnalyticsService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    public async Task WriteBatchAsync(
        IReadOnlyList<UsageEventInput> batch,
        CancellationToken cancellationToken = default)
    {
        if (batch.Count == 0)
            return;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        foreach (var item in batch)
        {
            var occurred = item.OccurredUtc.Kind == DateTimeKind.Utc
                ? item.OccurredUtc
                : DateTime.SpecifyKind(item.OccurredUtc, DateTimeKind.Utc);

            db.UsageEvents.Add(new UsageEventEntity
            {
                OccurredUtc = occurred,
                DayUtc = occurred.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EventType = Truncate(item.EventType, 32) ?? UsageEventTypes.PageView,
                TrafficClass = Truncate(item.TrafficClass, 16) ?? UsageTrafficClass.Human,
                Sport = Truncate(item.Sport, 8) ?? "NBA",
                RouteTemplate = Truncate(item.RouteTemplate, 128) ?? "/",
                TargetKey = Truncate(item.TargetKey, 128),
                TargetLabel = Truncate(item.TargetLabel, 160),
                ReferrerHost = Truncate(item.ReferrerHost, 128) ?? "direct",
                VisitorHash = Truncate(item.VisitorHash, 32) ?? "anon",
                IsReturning = item.IsReturning,
                UserAgentFamily = Truncate(item.UserAgentFamily, 64)
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Result<UsageDashboardDto>> GetDashboardAsync(
        int days = 30,
        CancellationToken cancellationToken = default)
    {
        var windowDays = Math.Clamp(days, 1, 365);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = today.AddDays(-(windowDays - 1));
        var startDayStr = startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var rollups = await db.UsageDailyRollups
            .AsNoTracking()
            .Where(r => string.Compare(r.DayUtc, startDayStr) >= 0)
            .ToListAsync(cancellationToken);

        var rolledUpDays = rollups
            .Where(r => r.DimensionType == UsageRollupDimensions.Summary)
            .Select(r => r.DayUtc)
            .ToHashSet(StringComparer.Ordinal);

        var liveEvents = await db.UsageEvents
            .AsNoTracking()
            .Where(e => string.Compare(e.DayUtc, startDayStr) >= 0
                && !rolledUpDays.Contains(e.DayUtc)
                && e.TrafficClass != UsageTrafficClass.Crawler)
            .ToListAsync(cancellationToken);

        var rawEventCount = await db.UsageEvents.AsNoTracking().CountAsync(cancellationToken);
        var oldestRawUtc = rawEventCount > 0
            ? await db.UsageEvents.AsNoTracking().MinAsync(e => (DateTime?)e.OccurredUtc, cancellationToken)
            : null;
        var lastRollupUtc = await db.UsageDailyRollups
            .AsNoTracking()
            .MaxAsync(r => (DateTime?)r.UpdatedUtc, cancellationToken);

        // Daily accumulators keyed by yyyy-MM-dd
        var dailyMap = new Dictionary<string, DailyAccumulator>(StringComparer.Ordinal);
        for (var i = 0; i < windowDays; i++)
        {
            var d = startDate.AddDays(i).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            dailyMap[d] = new DailyAccumulator(d);
        }

        var referrerTotals = new Dictionary<string, DimAccumulator>(StringComparer.OrdinalIgnoreCase);
        var routeTotals = new Dictionary<string, DimAccumulator>(StringComparer.OrdinalIgnoreCase);
        var gameTotals = new Dictionary<string, DimAccumulator>(StringComparer.OrdinalIgnoreCase);
        var eventTotals = new Dictionary<string, DimAccumulator>(StringComparer.OrdinalIgnoreCase);
        int nbaViews = 0;
        int nhlViews = 0;

        // 1. Fold rolled-up days
        foreach (var r in rollups)
        {
            if (!dailyMap.TryGetValue(r.DayUtc, out var dayAcc))
                continue;

            switch (r.DimensionType)
            {
                case UsageRollupDimensions.Summary:
                    dayAcc.UniqueVisitors += r.UniqueVisitors;
                    dayAcc.ReturningVisitors += r.ReturningVisitors;
                    dayAcc.SocialUnfurls += r.SocialUnfurls;
                    break;
                case UsageRollupDimensions.EventType:
                    AddDim(eventTotals, r.DimensionKey, UsageEventTypes.DisplayLabel(r.DimensionKey), r.EventCount, r.UniqueVisitors);
                    if (r.DimensionKey == UsageEventTypes.PageView)
                        dayAcc.PageViews += r.EventCount;
                    else if (r.DimensionKey == UsageEventTypes.GameView)
                        dayAcc.GameViews += r.EventCount;
                    else if (UsageEventTypes.IsShareOrExportAction(r.DimensionKey))
                        dayAcc.Actions += r.EventCount;
                    break;
                case UsageRollupDimensions.Sport:
                    if (string.Equals(r.DimensionKey, "NBA", StringComparison.OrdinalIgnoreCase))
                        nbaViews += r.EventCount;
                    else if (string.Equals(r.DimensionKey, "NHL", StringComparison.OrdinalIgnoreCase))
                        nhlViews += r.EventCount;
                    break;
                case UsageRollupDimensions.Referrer:
                    AddDim(referrerTotals, r.DimensionKey, r.DimensionLabel ?? r.DimensionKey, r.EventCount, r.UniqueVisitors);
                    break;
                case UsageRollupDimensions.Route:
                    AddDim(routeTotals, r.DimensionKey, r.DimensionLabel ?? r.DimensionKey, r.EventCount, r.UniqueVisitors);
                    break;
                case UsageRollupDimensions.Game:
                    AddDim(gameTotals, r.DimensionKey, r.DimensionLabel ?? r.DimensionKey, r.EventCount, r.UniqueVisitors);
                    break;
            }
        }

        // 2. Fold unrolled live days (today + any day not yet rolled up)
        foreach (var dayGroup in liveEvents.GroupBy(e => e.DayUtc, StringComparer.Ordinal))
        {
            if (!dailyMap.TryGetValue(dayGroup.Key, out var dayAcc))
                continue;

            var humanEvents = dayGroup.Where(e => e.TrafficClass == UsageTrafficClass.Human).ToList();
            var unfurlEvents = dayGroup.Where(e => e.TrafficClass == UsageTrafficClass.SocialUnfurl).ToList();

            var uniqueHumans = humanEvents.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count();
            var returningHumans = humanEvents.Where(e => e.IsReturning).Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count();

            dayAcc.UniqueVisitors += uniqueHumans;
            dayAcc.ReturningVisitors += returningHumans;
            dayAcc.SocialUnfurls += unfurlEvents.Count;

            if (unfurlEvents.Count > 0)
            {
                AddDim(eventTotals, UsageEventTypes.SocialUnfurl, UsageEventTypes.DisplayLabel(UsageEventTypes.SocialUnfurl), unfurlEvents.Count, unfurlEvents.Select(e => e.VisitorHash).Distinct().Count());
            }

            foreach (var evGroup in humanEvents.GroupBy(e => e.EventType, StringComparer.OrdinalIgnoreCase))
            {
                var cnt = evGroup.Count();
                var uniq = evGroup.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count();
                var key = evGroup.Key.ToLowerInvariant();
                AddDim(eventTotals, key, UsageEventTypes.DisplayLabel(key), cnt, uniq);

                if (key == UsageEventTypes.PageView)
                    dayAcc.PageViews += cnt;
                else if (key == UsageEventTypes.GameView)
                    dayAcc.GameViews += cnt;
                else if (UsageEventTypes.IsShareOrExportAction(key))
                    dayAcc.Actions += cnt;
            }

            var pageViews = humanEvents.Where(e => e.EventType == UsageEventTypes.PageView).ToList();
            nbaViews += pageViews.Count(e => string.Equals(e.Sport, "NBA", StringComparison.OrdinalIgnoreCase));
            nhlViews += pageViews.Count(e => string.Equals(e.Sport, "NHL", StringComparison.OrdinalIgnoreCase));

            foreach (var refGroup in pageViews.GroupBy(e => e.ReferrerHost, StringComparer.OrdinalIgnoreCase))
            {
                AddDim(referrerTotals, refGroup.Key, refGroup.Key, refGroup.Count(), refGroup.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count());
            }

            foreach (var routeGroup in pageViews.GroupBy(e => e.RouteTemplate, StringComparer.OrdinalIgnoreCase))
            {
                AddDim(routeTotals, routeGroup.Key, routeGroup.Key, routeGroup.Count(), routeGroup.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count());
            }

            foreach (var gameGroup in humanEvents
                .Where(e => e.EventType == UsageEventTypes.GameView && !string.IsNullOrWhiteSpace(e.TargetKey))
                .GroupBy(e => e.TargetKey!, StringComparer.OrdinalIgnoreCase))
            {
                var label = gameGroup.Select(e => e.TargetLabel).FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)) ?? gameGroup.Key;
                AddDim(gameTotals, gameGroup.Key, label, gameGroup.Count(), gameGroup.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count());
            }
        }

        var series = dailyMap.Values
            .OrderBy(d => d.DayUtc, StringComparer.Ordinal)
            .Select(d => new UsageDailyPoint(
                d.DayUtc,
                d.UniqueVisitors,
                d.ReturningVisitors,
                d.PageViews,
                d.GameViews,
                d.Actions,
                d.SocialUnfurls))
            .ToList();

        var totalUnique = series.Sum(s => s.UniqueVisitors);
        var totalReturning = series.Sum(s => s.ReturningVisitors);
        var totalPageViews = series.Sum(s => s.PageViews);
        var totalGameViews = series.Sum(s => s.GameViews);
        var totalActions = series.Sum(s => s.Actions);
        var totalUnfurls = series.Sum(s => s.SocialUnfurls);

        var returningPct = totalUnique > 0 ? Math.Round(100.0 * totalReturning / totalUnique, 1) : 0.0;
        var shareConversionPct = totalGameViews > 0 ? Math.Round(100.0 * totalActions / totalGameViews, 1) : 0.0;

        return Result.Success(new UsageDashboardDto(
            WindowDays: windowDays,
            UniqueVisitors: totalUnique,
            ReturningVisitors: totalReturning,
            ReturningPct: returningPct,
            TotalPageViews: totalPageViews,
            GameViews: totalGameViews,
            ShareAndExportActions: totalActions,
            SocialUnfurls: totalUnfurls,
            NbaViews: nbaViews,
            NhlViews: nhlViews,
            ShareConversionPct: shareConversionPct,
            RawEventCount: rawEventCount,
            OldestRawEventUtc: oldestRawUtc,
            LastRollupUtc: lastRollupUtc,
            DailySeries: series,
            TopReferrers: ToTopRows(referrerTotals, 10),
            TopRoutes: ToTopRows(routeTotals, 10),
            TopGames: ToTopRows(gameTotals, 10),
            EventBreakdown: ToTopRows(eventTotals, 15)));
    }

    public async Task<Result<UsageRollupResultDto>> RollupAndPruneAsync(
        int retentionDays = 30,
        CancellationToken cancellationToken = default)
    {
        var safeRetention = Math.Clamp(retentionDays, 7, 365);
        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        var todayStr = todayUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var cutoffStr = todayUtc.AddDays(-safeRetention).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var pendingDays = await db.UsageEvents
            .AsNoTracking()
            .Where(e => string.Compare(e.DayUtc, todayStr) < 0)
            .Select(e => e.DayUtc)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var daysRolledUp = 0;

        foreach (var day in pendingDays)
        {
            var dayEvents = await db.UsageEvents
                .AsNoTracking()
                .Where(e => e.DayUtc == day && e.TrafficClass != UsageTrafficClass.Crawler)
                .ToListAsync(cancellationToken);

            var existingRollups = await db.UsageDailyRollups
                .Where(r => r.DayUtc == day)
                .ToListAsync(cancellationToken);

            if (existingRollups.Count > 0)
            {
                db.UsageDailyRollups.RemoveRange(existingRollups);
            }

            var humanEvents = dayEvents.Where(e => e.TrafficClass == UsageTrafficClass.Human).ToList();
            var unfurlEvents = dayEvents.Where(e => e.TrafficClass == UsageTrafficClass.SocialUnfurl).ToList();

            var uniqueHumans = humanEvents.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count();
            var returningHumans = humanEvents.Where(e => e.IsReturning).Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count();

            db.UsageDailyRollups.Add(new UsageDailyRollupEntity
            {
                DayUtc = day,
                DimensionType = UsageRollupDimensions.Summary,
                DimensionKey = "all",
                DimensionLabel = "All Traffic",
                EventCount = humanEvents.Count,
                UniqueVisitors = uniqueHumans,
                ReturningVisitors = returningHumans,
                SocialUnfurls = unfurlEvents.Count,
                UpdatedUtc = now
            });

            if (unfurlEvents.Count > 0)
            {
                db.UsageDailyRollups.Add(new UsageDailyRollupEntity
                {
                    DayUtc = day,
                    DimensionType = UsageRollupDimensions.EventType,
                    DimensionKey = UsageEventTypes.SocialUnfurl,
                    DimensionLabel = UsageEventTypes.DisplayLabel(UsageEventTypes.SocialUnfurl),
                    EventCount = unfurlEvents.Count,
                    UniqueVisitors = unfurlEvents.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count(),
                    UpdatedUtc = now
                });
            }

            foreach (var evGroup in humanEvents.GroupBy(e => e.EventType.ToLowerInvariant(), StringComparer.Ordinal))
            {
                db.UsageDailyRollups.Add(new UsageDailyRollupEntity
                {
                    DayUtc = day,
                    DimensionType = UsageRollupDimensions.EventType,
                    DimensionKey = evGroup.Key,
                    DimensionLabel = UsageEventTypes.DisplayLabel(evGroup.Key),
                    EventCount = evGroup.Count(),
                    UniqueVisitors = evGroup.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count(),
                    UpdatedUtc = now
                });
            }

            var pageViews = humanEvents.Where(e => e.EventType == UsageEventTypes.PageView).ToList();

            foreach (var sportGroup in pageViews.GroupBy(e => e.Sport.ToUpperInvariant(), StringComparer.Ordinal))
            {
                db.UsageDailyRollups.Add(new UsageDailyRollupEntity
                {
                    DayUtc = day,
                    DimensionType = UsageRollupDimensions.Sport,
                    DimensionKey = sportGroup.Key,
                    DimensionLabel = sportGroup.Key,
                    EventCount = sportGroup.Count(),
                    UniqueVisitors = sportGroup.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count(),
                    UpdatedUtc = now
                });
            }

            foreach (var refGroup in pageViews.GroupBy(e => e.ReferrerHost.ToLowerInvariant(), StringComparer.Ordinal))
            {
                db.UsageDailyRollups.Add(new UsageDailyRollupEntity
                {
                    DayUtc = day,
                    DimensionType = UsageRollupDimensions.Referrer,
                    DimensionKey = refGroup.Key,
                    DimensionLabel = refGroup.Key,
                    EventCount = refGroup.Count(),
                    UniqueVisitors = refGroup.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count(),
                    UpdatedUtc = now
                });
            }

            foreach (var routeGroup in pageViews.GroupBy(e => e.RouteTemplate.ToLowerInvariant(), StringComparer.Ordinal))
            {
                db.UsageDailyRollups.Add(new UsageDailyRollupEntity
                {
                    DayUtc = day,
                    DimensionType = UsageRollupDimensions.Route,
                    DimensionKey = routeGroup.Key,
                    DimensionLabel = routeGroup.Key,
                    EventCount = routeGroup.Count(),
                    UniqueVisitors = routeGroup.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count(),
                    UpdatedUtc = now
                });
            }

            foreach (var gameGroup in humanEvents
                .Where(e => e.EventType == UsageEventTypes.GameView && !string.IsNullOrWhiteSpace(e.TargetKey))
                .GroupBy(e => e.TargetKey!, StringComparer.OrdinalIgnoreCase))
            {
                var label = gameGroup.Select(e => e.TargetLabel).FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)) ?? gameGroup.Key;
                db.UsageDailyRollups.Add(new UsageDailyRollupEntity
                {
                    DayUtc = day,
                    DimensionType = UsageRollupDimensions.Game,
                    DimensionKey = gameGroup.Key,
                    DimensionLabel = Truncate(label, 160),
                    EventCount = gameGroup.Count(),
                    UniqueVisitors = gameGroup.Select(e => e.VisitorHash).Distinct(StringComparer.Ordinal).Count(),
                    UpdatedUtc = now
                });
            }

            await db.SaveChangesAsync(cancellationToken);
            daysRolledUp++;
        }

        var pruned = await db.UsageEvents
            .Where(e => string.Compare(e.DayUtc, cutoffStr) < 0)
            .ExecuteDeleteAsync(cancellationToken);

        return Result.Success(new UsageRollupResultDto(daysRolledUp, pruned));
    }

    public async Task<Result<LaunchReadinessDto>> GetLaunchReadinessAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var recentCutoff = now.AddHours(-36);

        var nbaState = await db.ScraperScheduleStates.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Sport == "NBA", cancellationToken);
        var nhlState = await db.ScraperScheduleStates.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Sport == "NHL", cancellationToken);

        var gradedCount = await db.GamePredictionSnapshots.AsNoTracking()
            .CountAsync(x => x.GradedUtc != null, cancellationToken);

        var rawUsageCount = await db.UsageEvents.AsNoTracking().CountAsync(cancellationToken);
        var rollupCount = await db.UsageDailyRollups.AsNoTracking().CountAsync(cancellationToken);

        var nbaHealthy = nbaState?.LastSuccessUtc is { } nbaOk && nbaOk >= recentCutoff && string.IsNullOrWhiteSpace(nbaState.LastErrorMessage);
        var nhlHealthy = nhlState?.LastSuccessUtc is { } nhlOk && nhlOk >= recentCutoff && string.IsNullOrWhiteSpace(nhlState.LastErrorMessage);
        var ledgerReady = gradedCount >= 25;
        var telemetryActive = rawUsageCount > 0 || rollupCount > 0;
        var gaStage = string.IsNullOrWhiteSpace(AppIdentity.ReleaseStage);

        var checks = new List<LaunchReadinessCheckDto>
        {
            new(
                "nba-pipeline",
                "NBA Automated Pipeline",
                nbaHealthy,
                nbaState?.LastSuccessUtc is { } ns
                    ? $"Last success {ns:MMM dd HH:mm} UTC" + (string.IsNullOrWhiteSpace(nbaState.LastErrorMessage) ? "" : " (error present)")
                    : "No recent NBA sync recorded",
                "Operations"),
            new(
                "nhl-pipeline",
                "NHL Automated Pipeline",
                nhlHealthy,
                nhlState?.LastSuccessUtc is { } hs
                    ? $"Last success {hs:MMM dd HH:mm} UTC" + (string.IsNullOrWhiteSpace(nhlState.LastErrorMessage) ? "" : " (error present)")
                    : "No recent NHL sync recorded",
                "Operations"),
            new(
                "audited-ledger",
                "Audited Prediction Ledger",
                ledgerReady,
                $"{gradedCount:N0} graded frozen predictions (target: 25+)",
                "Intelligence"),
            new(
                "usage-telemetry",
                "First-Party Usage Telemetry",
                telemetryActive,
                telemetryActive
                    ? $"{rawUsageCount:N0} live events · {rollupCount:N0} daily rollup rows"
                    : "Awaiting first non-admin visitor events",
                "Growth"),
            new(
                "release-stage",
                "Public Release Stage",
                gaStage,
                gaStage ? "General Availability (v1.0)" : $"Currently marked as {AppIdentity.ReleaseStage}",
                "Release")
        };

        var passed = checks.Count(c => c.Passed);
        return Result.Success(new LaunchReadinessDto(
            PassedCount: passed,
            TotalCount: checks.Count,
            ReadyForV1: passed == checks.Count,
            Checks: checks));
    }

    private static void AddDim(
        Dictionary<string, DimAccumulator> map,
        string key,
        string label,
        int count,
        int uniqueVisitors)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        if (!map.TryGetValue(key, out var acc))
        {
            acc = new DimAccumulator(key, string.IsNullOrWhiteSpace(label) ? key : label);
            map[key] = acc;
        }
        else if (!string.IsNullOrWhiteSpace(label) && string.Equals(acc.Label, acc.Key, StringComparison.OrdinalIgnoreCase))
        {
            acc.Label = label;
        }

        acc.Count += count;
        acc.UniqueVisitors += uniqueVisitors;
    }

    private static List<UsageDimensionRow> ToTopRows(Dictionary<string, DimAccumulator> map, int limit) =>
        map.Values
            .OrderByDescending(x => x.Count)
            .ThenByDescending(x => x.UniqueVisitors)
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .Select(x => new UsageDimensionRow(x.Key, x.Label, x.Count, x.UniqueVisitors))
            .ToList();

    private static string? Truncate(string? value, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLen ? trimmed : trimmed[..maxLen];
    }

    private sealed class DailyAccumulator(string dayUtc)
    {
        public string DayUtc { get; } = dayUtc;
        public int UniqueVisitors { get; set; }
        public int ReturningVisitors { get; set; }
        public int PageViews { get; set; }
        public int GameViews { get; set; }
        public int Actions { get; set; }
        public int SocialUnfurls { get; set; }
    }

    private sealed class DimAccumulator(string key, string label)
    {
        public string Key { get; } = key;
        public string Label { get; set; } = label;
        public int Count { get; set; }
        public int UniqueVisitors { get; set; }
    }
}
