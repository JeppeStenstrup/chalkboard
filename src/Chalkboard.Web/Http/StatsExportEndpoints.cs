using System.Globalization;
using System.Text;
using Chalkboard.Core.Auth;
using Chalkboard.Core.Features;
using Chalkboard.Core.Nba;
using Chalkboard.Core.Nhl;
using Chalkboard.Data;
using Chalkboard.Data.Features;
using Chalkboard.Data.Nba;
using Chalkboard.Data.Nhl;
using Chalkboard.Data.Settings;

namespace Chalkboard.Web.Http;

public static class StatsExportEndpoints
{
    public static IEndpointRouteBuilder MapStatsExportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/stats/export.csv", ExportPlayerStatsCsvAsync);
        endpoints.MapGet("/api/fun-stats/digest.md", ExportFunStatsDigestAsync);
        return endpoints;
    }

    private static async Task<IResult> ExportPlayerStatsCsvAsync(
        HttpContext httpContext,
        FeatureFlagCache featureFlags,
        PlayerStatsService statsService,
        NhlStatsService nhlStatsService,
        string? sport,
        string? role,
        string? team,
        string? search,
        int? minGp,
        double? minMpg,
        string? sortBy,
        bool? desc,
        CancellationToken ct)
    {
        if (httpContext.User.Identity?.IsAuthenticated != true)
        {
            return Results.Unauthorized();
        }

        if (!httpContext.User.IsInRole(UserRoles.Admin) && !featureFlags.IsFeatureEnabled(FeatureKeys.AnalyticsPlayers))
        {
            return Results.NotFound();
        }

        if (string.Equals(sport, "nhl", StringComparison.OrdinalIgnoreCase))
        {
            if (!httpContext.User.IsInRole(UserRoles.Admin) && !featureFlags.IsFeatureEnabled(FeatureKeys.SportNhl))
                return Results.NotFound();

            var nhlRes = await nhlStatsService.GetSeasonPlayerStatsAsync(
                team, search, minGp ?? 0, minMpg ?? 0, ParseRules(httpContext.Request.Query["rule"]),
                string.IsNullOrWhiteSpace(sortBy) ? "pts" : sortBy, desc ?? true, ct);
            if (!nhlRes.TryGetValue(out var nhlData))
                return nhlRes.ToHttpResult();

            var nhlSb = new StringBuilder();
            if (string.Equals(role, "goalies", StringComparison.OrdinalIgnoreCase))
            {
                nhlSb.AppendLine("Goalie,Team,GP,GS,W,L,OTL,SV%,GAA,SA,SV,GA,SO,TOI");
                foreach (var g in nhlData.Goalies)
                {
                    nhlSb.AppendLine(string.Join(",",
                        Csv(g.PlayerName), Csv(g.TeamAbbreviation),
                        g.GamesPlayed, g.GamesStarted, g.Wins, g.Losses, g.OtLosses,
                        g.SavePct.ToString(".000", CultureInfo.InvariantCulture),
                        g.GoalsAgainstAvg.ToString("0.00", CultureInfo.InvariantCulture),
                        g.ShotsAgainst, g.Saves, g.GoalsAgainst, g.Shutouts,
                        g.ToiMinutes.ToString("0", CultureInfo.InvariantCulture)));
                }
            }
            else
            {
                nhlSb.AppendLine("Skater,Team,Pos,GP,G,A,PTS,+/-,PIM,PPG,SHG,GWG,OTG,SOG,SH%,TOI/G,FO%");
                foreach (var s in nhlData.Skaters)
                {
                    nhlSb.AppendLine(string.Join(",",
                        Csv(s.PlayerName), Csv(s.TeamAbbreviation), Csv(s.Position),
                        s.GamesPlayed, s.Goals, s.Assists, s.Points, s.PlusMinus, s.PenaltyMinutes,
                        s.PowerPlayGoals, s.ShorthandedGoals, s.GameWinningGoals, s.OvertimeGoals,
                        s.Shots, s.ShootingPct.ToString("0.0", CultureInfo.InvariantCulture),
                        s.AvgToiMinutes.ToString("0.0", CultureInfo.InvariantCulture),
                        s.FaceoffWinPct.ToString("0.0", CultureInfo.InvariantCulture)));
                }
            }

            var nhlSuffix = string.IsNullOrWhiteSpace(team) ? "nhl" : team.Trim().ToLowerInvariant();
            return Results.File(Encoding.UTF8.GetBytes(nhlSb.ToString()), "text/csv; charset=utf-8", $"chalkboard-nhl-stats-{nhlSuffix}.csv");
        }
        var rules = ParseRules(httpContext.Request.Query["rule"]);

        var result = await statsService.QuerySeasonStatsAsync(
            new PlayerStatsQuery(
                TeamAbbreviation: string.IsNullOrWhiteSpace(team) ? null : team,
                SearchTerm: search,
                MinGamesPlayed: minGp,
                MinMinutesPerGame: minMpg,
                NumericRules: rules,
                SortBy: string.IsNullOrWhiteSpace(sortBy) ? "pts" : sortBy,
                SortDescending: desc ?? true),
            ct);

        if (!result.TryGetValue(out var data))
        {
            return result.ToHttpResult();
        }

        var sb = new StringBuilder();
        sb.AppendLine("Player,Team,Season,GP,MIN,PTS,REB,AST,STL,BLK,TOV,FG%,3P%,FT%,eFG%,TS%,USG%,NetRtg,AST/TO,PIE%,ClutchPTS,DD2,TD3,College,Country,Draft");

        foreach (var p in data.Players)
        {
            var draft = p.IsUndrafted
                ? "Undrafted"
                : string.IsNullOrWhiteSpace(p.DraftYear)
                    ? ""
                    : $"{p.DraftYear} R{p.DraftRound} #{p.DraftNumber}";

            sb.AppendLine(string.Join(",",
                Csv(p.PlayerName),
                Csv(p.TeamAbbreviation),
                Csv(p.Season),
                p.GamesPlayed.ToString(CultureInfo.InvariantCulture),
                F(p.MinutesPerGame),
                F(p.Pts),
                F(p.Reb),
                F(p.Ast),
                F(p.Stl),
                F(p.Blk),
                F(p.Tov),
                FPct(p.FgPct),
                FPct(p.Fg3Pct),
                FPct(p.FtPct),
                FPct(p.EfgPct),
                FPct(p.TsPct),
                FPct(p.UsgPct),
                FNull(p.NetRating),
                FNull(p.AstToRatio, "0.00"),
                FPct(p.Pie),
                FNull(p.ClutchPts),
                p.DoubleDoubles.ToString(CultureInfo.InvariantCulture),
                p.TripleDoubles.ToString(CultureInfo.InvariantCulture),
                Csv(p.College ?? ""),
                Csv(p.Country ?? ""),
                Csv(draft)));
        }

        var suffix = string.IsNullOrWhiteSpace(team) ? "nba" : team.Trim().ToLowerInvariant();
        var fileName = $"chalkboard-player-stats-{suffix}.csv";
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        return Results.File(bytes, "text/csv; charset=utf-8", fileName);
    }

    private static async Task<IResult> ExportFunStatsDigestAsync(
        HttpContext httpContext,
        FeatureFlagCache featureFlags,
        PlayerStatsService statsService,
        NhlStatsService nhlStatsService,
        UserSettingsService settingsService,
        ChalkboardPreferences preferences,
        string? sport,
        bool? focusOnly,
        CancellationToken ct)
    {
        if (httpContext.User.Identity?.IsAuthenticated != true)
        {
            return Results.Unauthorized();
        }

        if (!httpContext.User.IsInRole(UserRoles.Admin) && !featureFlags.IsFeatureEnabled(FeatureKeys.AnalyticsFunStats))
        {
            return Results.NotFound();
        }
        int? userId = AuthEndpoints.TryGetUserId(httpContext.User, out var id) ? id : null;
        await settingsService.GetSettingsAsync(userId, ct);

        if (string.Equals(sport, "nhl", StringComparison.OrdinalIgnoreCase))
        {
            if (!httpContext.User.IsInRole(UserRoles.Admin) && !featureFlags.IsFeatureEnabled(FeatureKeys.SportNhl))
                return Results.NotFound();

            var nhlRes = await nhlStatsService.GetFunStatsDataAsync(ct);
            if (!nhlRes.TryGetValue(out var data))
                return nhlRes.ToHttpResult();

            var nhlReport = NhlFunStatsEngine.BuildReport(
                data.Season, data.Skaters, data.Goalies, data.SkaterLogs, data.GoalieLogs,
                preferences.DefaultNhlTeamAbbreviation, focusOnly ?? false);
            var md = NhlFunStatsEngine.FormatMarkdownDigest(nhlReport);
            var nhlScope = (focusOnly ?? false) ? preferences.DefaultNhlTeamAbbreviation.ToLowerInvariant() : "nhl";
            return Results.File(Encoding.UTF8.GetBytes(md), "text/markdown; charset=utf-8", $"chalkboard-nhl-fun-stats-{nhlScope}.md");
        }

        var playersRes = await statsService.GetAllSeasonStatsAsync(ct);
        if (!playersRes.TryGetValue(out var players))
        {
            return playersRes.ToHttpResult();
        }

        var logsRes = await statsService.GetAllGameLogsAsync(ct);
        if (!logsRes.TryGetValue(out var logs))
        {
            return logsRes.ToHttpResult();
        }

        var report = FunStatsEngine.BuildReport(
            players,
            logs,
            focusTeam: preferences.DefaultTeamAbbreviation,
            focusTeamOnly: focusOnly ?? false);

        var markdown = FunStatsEngine.FormatMarkdownDigest(report);
        var bytes = Encoding.UTF8.GetBytes(markdown);
        var scope = (focusOnly ?? false) ? preferences.DefaultTeamAbbreviation.ToLowerInvariant() : "nba";
        return Results.File(bytes, "text/markdown; charset=utf-8", $"chalkboard-fun-stats-{scope}.md");
    }

    private static List<NumericStatRule> ParseRules(Microsoft.Extensions.Primitives.StringValues rawRules)
    {
        var parsed = new List<NumericStatRule>();
        foreach (var raw in rawRules)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var parts = raw.Split(':');
            if (parts.Length != 3) continue;
            if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var val)) continue;

            var op = parts[1].ToLowerInvariant() switch
            {
                "gte" => StatComparisonOperator.GreaterThanOrEqual,
                "lte" => StatComparisonOperator.LessThanOrEqual,
                "eq" => StatComparisonOperator.Equal,
                _ => StatComparisonOperator.GreaterThanOrEqual
            };

            parsed.Add(new NumericStatRule(parts[0], op, val));
        }

        return parsed;
    }

    private static string Csv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }

    private static string F(double val) => val.ToString("0.0", CultureInfo.InvariantCulture);
    private static string FNull(double? val, string fmt = "0.0") => val.HasValue ? val.Value.ToString(fmt, CultureInfo.InvariantCulture) : "";
    private static string FPct(double? ratio) => ratio.HasValue ? (ratio.Value * 100.0).ToString("0.0", CultureInfo.InvariantCulture) : "";
}
