using System.Text;
using Chalkboard.Application.Features.GameDetail;
using Chalkboard.Application.Features.Nba.FunStats;
using Chalkboard.Application.Features.Nhl.FunStats;
using Chalkboard.Core.Admin;
using Chalkboard.Core.Auth;
using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Core.Features;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Features;
using Mediator;

namespace Chalkboard.Web.Http;

public static class ShareCardEndpoints
{
    public static IEndpointRouteBuilder MapShareCardEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/cards/{sport}/game/{gameId}/card.png", (HttpContext ctx, string sport, string gameId, FeatureFlagCache flags, UsageEventQueue queue, ShareCardPngRasterizer rasterizer, IMediator mediator, string? download, CancellationToken ct) =>
            HandleGameCardAsync(ctx, sport, gameId, mode: "auto", format: "png", IsTruthy(download), flags, queue, rasterizer, mediator, ct));

        endpoints.MapGet("/api/cards/{sport}/game/{gameId}/autopsy.png", (HttpContext ctx, string sport, string gameId, FeatureFlagCache flags, UsageEventQueue queue, ShareCardPngRasterizer rasterizer, IMediator mediator, string? download, CancellationToken ct) =>
            HandleGameCardAsync(ctx, sport, gameId, mode: "autopsy", format: "png", IsTruthy(download), flags, queue, rasterizer, mediator, ct));

        endpoints.MapGet("/api/cards/{sport}/game/{gameId}/autopsy.svg", (HttpContext ctx, string sport, string gameId, FeatureFlagCache flags, UsageEventQueue queue, ShareCardPngRasterizer rasterizer, IMediator mediator, string? download, CancellationToken ct) =>
            HandleGameCardAsync(ctx, sport, gameId, mode: "autopsy", format: "svg", IsTruthy(download), flags, queue, rasterizer, mediator, ct));

        endpoints.MapGet("/api/cards/{sport}/game/{gameId}/preview.png", (HttpContext ctx, string sport, string gameId, FeatureFlagCache flags, UsageEventQueue queue, ShareCardPngRasterizer rasterizer, IMediator mediator, string? download, CancellationToken ct) =>
            HandleGameCardAsync(ctx, sport, gameId, mode: "preview", format: "png", IsTruthy(download), flags, queue, rasterizer, mediator, ct));

        endpoints.MapGet("/api/cards/{sport}/game/{gameId}/preview.svg", (HttpContext ctx, string sport, string gameId, FeatureFlagCache flags, UsageEventQueue queue, ShareCardPngRasterizer rasterizer, IMediator mediator, string? download, CancellationToken ct) =>
            HandleGameCardAsync(ctx, sport, gameId, mode: "preview", format: "svg", IsTruthy(download), flags, queue, rasterizer, mediator, ct));

        endpoints.MapGet("/api/cards/{sport}/game/{gameId}/reddit.md", HandleGameRedditMarkdownAsync);

        endpoints.MapGet("/api/cards/{sport}/fun-stat/{category}.png", (HttpContext ctx, string sport, string category, FeatureFlagCache flags, UsageEventQueue queue, ShareCardPngRasterizer rasterizer, IMediator mediator, string? download, CancellationToken ct) =>
            HandleFunStatCardAsync(ctx, sport, category, format: "png", IsTruthy(download), flags, queue, rasterizer, mediator, ct));

        endpoints.MapGet("/api/cards/{sport}/fun-stat/{category}.svg", (HttpContext ctx, string sport, string category, FeatureFlagCache flags, UsageEventQueue queue, ShareCardPngRasterizer rasterizer, IMediator mediator, string? download, CancellationToken ct) =>
            HandleFunStatCardAsync(ctx, sport, category, format: "svg", IsTruthy(download), flags, queue, rasterizer, mediator, ct));

        return endpoints;
    }

    private static async Task<IResult> HandleGameCardAsync(
        HttpContext ctx,
        string sport,
        string gameId,
        string mode,
        string format,
        bool download,
        FeatureFlagCache flags,
        UsageEventQueue queue,
        ShareCardPngRasterizer rasterizer,
        IMediator mediator,
        CancellationToken ct)
    {
        var sportKind = ParseSport(sport);
        if (sportKind == SportKind.Nhl && !ctx.User.IsInRole(UserRoles.Admin) && !flags.IsFeatureEnabled(FeatureKeys.SportNhl))
            return Results.NotFound();

        var res = await mediator.Send(new GetGameDetailQuery(gameId, sportKind, null), ct);
        if (!res.TryGetValue(out var vm) || vm.Detail is null)
            return Results.NotFound();

        var d = vm.Detail;
        var siteLabel = $"{ctx.Request.Host.Value}/game/{gameId}";
        var cardData = new GameShareCardData(
            Sport: sportKind,
            GameId: d.GameId,
            Season: d.Season,
            GameDate: d.GameDate,
            StatusText: d.StatusText,
            IsCompleted: d.IsCompleted,
            AwayTeam: d.AwayTeam,
            AwayFullName: d.AwayFullName,
            AwayRecord: d.AwayRecord,
            AwayScore: d.AwayScore,
            HomeTeam: d.HomeTeam,
            HomeFullName: d.HomeFullName,
            HomeRecord: d.HomeRecord,
            HomeScore: d.HomeScore,
            Clash: d.Clash,
            Autopsy: d.Autopsy,
            ModelAccuracy: d.ModelAccuracy,
            SiteLabel: siteLabel);

        var forcePreview = string.Equals(mode, "preview", StringComparison.OrdinalIgnoreCase);
        if (download)
        {
            TrackCardAction(ctx, queue, UsageEventTypes.CardDownload, sportKind, "/api/cards", gameId, $"{d.AwayTeam} @ {d.HomeTeam}");
        }

        ctx.Response.Headers.CacheControl = "public, max-age=300";
        var fileStem = $"weakside-{sportKind.DisplayName().ToLowerInvariant()}-{d.AwayTeam.ToLowerInvariant()}-at-{d.HomeTeam.ToLowerInvariant()}-{gameId}";

        if (string.Equals(format, "svg", StringComparison.OrdinalIgnoreCase))
        {
            var svg = ShareCardSvgRenderer.RenderGameCardSvg(cardData, forcePreview);
            var bytes = Encoding.UTF8.GetBytes(svg);
            return download
                ? Results.File(bytes, "image/svg+xml; charset=utf-8", $"{fileStem}.svg")
                : Results.Bytes(bytes, "image/svg+xml; charset=utf-8");
        }

        var cacheKey = $"card:game:{sportKind}:{gameId}:{mode}:{(d.IsCompleted ? "final" : "pre")}:{d.AwayScore}:{d.HomeScore}:{d.ModelAccuracy?.GradedCount ?? 0}";
        var png = rasterizer.GetOrRenderPng(cacheKey, () => ShareCardSvgRenderer.RenderGameCardSvg(cardData, forcePreview));
        return download
            ? Results.File(png, "image/png", $"{fileStem}.png")
            : Results.Bytes(png, "image/png");
    }

    private static async Task<IResult> HandleGameRedditMarkdownAsync(
        HttpContext ctx,
        string sport,
        string gameId,
        FeatureFlagCache flags,
        UsageEventQueue queue,
        IMediator mediator,
        string? download,
        CancellationToken ct)
    {
        var sportKind = ParseSport(sport);
        if (sportKind == SportKind.Nhl && !ctx.User.IsInRole(UserRoles.Admin) && !flags.IsFeatureEnabled(FeatureKeys.SportNhl))
            return Results.NotFound();

        var res = await mediator.Send(new GetGameDetailQuery(gameId, sportKind, null), ct);
        if (!res.TryGetValue(out var vm) || vm.Detail is null)
            return Results.NotFound();

        var d = vm.Detail;
        var scheme = ctx.Request.Scheme;
        var host = ctx.Request.Host.Value;
        var gameUrl = $"{scheme}://{host}/game/{Uri.EscapeDataString(gameId)}{(sportKind == SportKind.Nhl ? "?sport=nhl" : string.Empty)}";
        var cardData = new GameShareCardData(
            Sport: sportKind,
            GameId: d.GameId,
            Season: d.Season,
            GameDate: d.GameDate,
            StatusText: d.StatusText,
            IsCompleted: d.IsCompleted,
            AwayTeam: d.AwayTeam,
            AwayFullName: d.AwayFullName,
            AwayRecord: d.AwayRecord,
            AwayScore: d.AwayScore,
            HomeTeam: d.HomeTeam,
            HomeFullName: d.HomeFullName,
            HomeRecord: d.HomeRecord,
            HomeScore: d.HomeScore,
            Clash: d.Clash,
            Autopsy: d.Autopsy,
            ModelAccuracy: d.ModelAccuracy,
            SiteLabel: $"{host}/game/{gameId}");

        var markdown = RedditMarkdownFormatter.FormatGameBreakdown(cardData, gameUrl);
        TrackCardAction(ctx, queue, UsageEventTypes.RedditCopy, sportKind, "/api/cards", gameId, $"{d.AwayTeam} @ {d.HomeTeam}");

        var bytes = Encoding.UTF8.GetBytes(markdown);
        if (IsTruthy(download))
        {
            var fileName = $"weakside-{sportKind.DisplayName().ToLowerInvariant()}-{d.AwayTeam.ToLowerInvariant()}-at-{d.HomeTeam.ToLowerInvariant()}-reddit.md";
            return Results.File(bytes, "text/markdown; charset=utf-8", fileName);
        }

        return Results.Text(markdown, "text/markdown; charset=utf-8");
    }

    private static async Task<IResult> HandleFunStatCardAsync(
        HttpContext ctx,
        string sport,
        string category,
        string format,
        bool download,
        FeatureFlagCache flags,
        UsageEventQueue queue,
        ShareCardPngRasterizer rasterizer,
        IMediator mediator,
        CancellationToken ct)
    {
        var sportKind = ParseSport(sport);
        if (!ctx.User.IsInRole(UserRoles.Admin) && !flags.IsFeatureEnabled(FeatureKeys.AnalyticsFunStats))
            return Results.NotFound();
        if (sportKind == SportKind.Nhl && !ctx.User.IsInRole(UserRoles.Admin) && !flags.IsFeatureEnabled(FeatureKeys.SportNhl))
            return Results.NotFound();

        var siteLabel = $"{ctx.Request.Host.Value}/fun-stats";
        FunStatShareCardData? cardData = null;

        if (sportKind == SportKind.Nhl)
        {
            var res = await mediator.Send(new GetNhlFunStatsQuery(FocusTeamAbbreviation: null, FocusOnly: false), ct);
            if (!res.TryGetValue(out var vm))
                return Results.NotFound();

            var boards = category.ToLowerInvariant() switch
            {
                "clubs" => vm.Report.SeasonClubs,
                "oddities" => vm.Report.SingleGameOddities,
                "streaks" => vm.Report.StreaksAndTrends,
                _ => vm.Report.SingleGameOddities.Concat(vm.Report.SeasonClubs).Concat(vm.Report.StreaksAndTrends).ToList()
            };
            var board = boards.FirstOrDefault(b => b.Rows.Count > 0);
            if (board is null)
                return Results.NotFound();

            cardData = new FunStatShareCardData(
                Sport: SportKind.Nhl,
                Season: vm.Season,
                CategoryTitle: board.Title,
                Subtitle: board.Subtitle,
                Rows: board.Rows.Take(5).Select((r, idx) => new FunStatShareRow(
                    $"#{idx + 1}",
                    $"{r.PlayerName} ({r.TeamAbbreviation})",
                    r.PrimaryMetric,
                    string.IsNullOrWhiteSpace(r.Context) ? r.StatLine : $"{r.StatLine} · {r.Context}")).ToList(),
                SiteLabel: siteLabel);
        }
        else
        {
            var res = await mediator.Send(new GetNbaFunStatsQuery(FocusOnly: false), ct);
            if (!res.TryGetValue(out var vm))
                return Results.NotFound();

            var boards = category.ToLowerInvariant() switch
            {
                "clubs" => vm.Report.SeasonClubs,
                "oddities" => vm.Report.SingleGameOddities,
                "streaks" => vm.Report.StreaksAndTrends,
                _ => vm.Report.SingleGameOddities.Concat(vm.Report.SeasonClubs).Concat(vm.Report.StreaksAndTrends).ToList()
            };
            var board = boards.FirstOrDefault(b => b.Rows.Count > 0);
            if (board is null)
                return Results.NotFound();

            cardData = new FunStatShareCardData(
                Sport: SportKind.Nba,
                Season: vm.Report.Season,
                CategoryTitle: board.Title,
                Subtitle: board.Subtitle,
                Rows: board.Rows.Take(5).Select((r, idx) => new FunStatShareRow(
                    $"#{idx + 1}",
                    $"{r.PlayerName} ({r.TeamAbbreviation})",
                    r.PrimaryMetric,
                    string.IsNullOrWhiteSpace(r.Context) ? r.StatLine : $"{r.StatLine} · {r.Context}")).ToList(),
                SiteLabel: siteLabel);
        }

        if (download)
        {
            TrackCardAction(ctx, queue, UsageEventTypes.CardDownload, sportKind, "/api/cards", $"fun-stat:{category}", cardData.CategoryTitle);
        }

        ctx.Response.Headers.CacheControl = "public, max-age=300";
        var fileStem = $"weakside-{sportKind.DisplayName().ToLowerInvariant()}-fun-stats-{category.ToLowerInvariant()}";

        if (string.Equals(format, "svg", StringComparison.OrdinalIgnoreCase))
        {
            var svg = ShareCardSvgRenderer.RenderFunStatSvg(cardData);
            var bytes = Encoding.UTF8.GetBytes(svg);
            return download
                ? Results.File(bytes, "image/svg+xml; charset=utf-8", $"{fileStem}.svg")
                : Results.Bytes(bytes, "image/svg+xml; charset=utf-8");
        }

        var cacheKey = $"card:funstat:{sportKind}:{category.ToLowerInvariant()}:{cardData.Season}:{DateTime.UtcNow:yyyyMMddHH}";
        var png = rasterizer.GetOrRenderPng(cacheKey, () => ShareCardSvgRenderer.RenderFunStatSvg(cardData));
        return download
            ? Results.File(png, "image/png", $"{fileStem}.png")
            : Results.Bytes(png, "image/png");
    }

    private static SportKind ParseSport(string? sport) =>
        string.Equals(sport, "nhl", StringComparison.OrdinalIgnoreCase) ? SportKind.Nhl : SportKind.Nba;

    private static bool IsTruthy(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && (string.Equals(value.Trim(), "1", StringComparison.Ordinal)
            || string.Equals(value.Trim(), "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value.Trim(), "yes", StringComparison.OrdinalIgnoreCase));

    private static void TrackCardAction(
        HttpContext ctx,
        UsageEventQueue queue,
        string eventType,
        SportKind sport,
        string routeTemplate,
        string? targetKey,
        string? targetLabel)
    {
        if (ctx.User.IsInRole(UserRoles.Admin))
            return;

        var visitorHash = ctx.Items.TryGetValue(UsageTrackingMiddleware.ItemVisitorHash, out var vh) && vh is string v
            ? v
            : queue.ComputeVisitorHash(ctx.Connection.RemoteIpAddress?.ToString(), ctx.Request.Headers.UserAgent.FirstOrDefault());
        var refHost = ctx.Items.TryGetValue(UsageTrackingMiddleware.ItemReferrerHost, out var rh) && rh is string r
            ? r
            : "direct";
        var isReturning = ctx.Items.TryGetValue(UsageTrackingMiddleware.ItemIsReturning, out var ir) && ir is bool b && b;
        var uaFamily = ctx.Items.TryGetValue(UsageTrackingMiddleware.ItemUaFamily, out var uf) && uf is string f ? f : null;

        queue.Enqueue(new UsageEventInput(
            OccurredUtc: DateTime.UtcNow,
            EventType: eventType,
            TrafficClass: UsageTrafficClass.Human,
            Sport: sport.DisplayName(),
            RouteTemplate: routeTemplate,
            TargetKey: targetKey,
            TargetLabel: targetLabel,
            ReferrerHost: refHost,
            VisitorHash: visitorHash,
            IsReturning: isReturning,
            UserAgentFamily: uaFamily));
    }
}
