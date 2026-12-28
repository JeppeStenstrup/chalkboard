using System.Globalization;
using System.Text;
using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Core.Nhl;
using Chalkboard.Data;
using Chalkboard.Data.Nba;
using Chalkboard.Data.Nhl;
using Chalkboard.Data.Settings;
using Mediator;

namespace Chalkboard.Application.Features.Exports;

public sealed record ExportFileVm(byte[] Content, string ContentType, string FileName);

public sealed record ExportPlayerStatsCsvQuery(
    SportKind Sport,
    string? Role,
    string? Team,
    string? Search,
    int? MinGp,
    double? MinMpg,
    string? SortBy,
    bool? Desc,
    IReadOnlyList<NumericStatRule> Rules) : IQuery<Result<ExportFileVm>>;

public sealed class ExportPlayerStatsCsvQueryHandler(
    PlayerStatsService statsService,
    NhlStatsService nhlStatsService) : IQueryHandler<ExportPlayerStatsCsvQuery, Result<ExportFileVm>>
{
    public async ValueTask<Result<ExportFileVm>> Handle(
        ExportPlayerStatsCsvQuery query,
        CancellationToken cancellationToken)
    {
        if (query.Sport == SportKind.Nhl)
        {
            var nhlRes = await nhlStatsService.GetSeasonPlayerStatsAsync(
                query.Team, query.Search, query.MinGp ?? 0, query.MinMpg ?? 0, query.Rules,
                string.IsNullOrWhiteSpace(query.SortBy) ? "pts" : query.SortBy, query.Desc ?? true, cancellationToken);

            return nhlRes.Map(nhlData =>
            {
                var nhlSb = new StringBuilder();
                if (string.Equals(query.Role, "goalies", StringComparison.OrdinalIgnoreCase))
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

                var nhlSuffix = string.IsNullOrWhiteSpace(query.Team) ? "nhl" : query.Team.Trim().ToLowerInvariant();
                return new ExportFileVm(
                    Encoding.UTF8.GetBytes(nhlSb.ToString()),
                    "text/csv; charset=utf-8",
                    $"chalkboard-nhl-stats-{nhlSuffix}.csv");
            });
        }

        var result = await statsService.QuerySeasonStatsAsync(
            new PlayerStatsQuery(
                TeamAbbreviation: string.IsNullOrWhiteSpace(query.Team) ? null : query.Team,
                SearchTerm: query.Search,
                MinGamesPlayed: query.MinGp,
                MinMinutesPerGame: query.MinMpg,
                NumericRules: query.Rules,
                SortBy: string.IsNullOrWhiteSpace(query.SortBy) ? "pts" : query.SortBy,
                SortDescending: query.Desc ?? true),
            cancellationToken);

        return result.Map(data =>
        {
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

            var suffix = string.IsNullOrWhiteSpace(query.Team) ? "nba" : query.Team.Trim().ToLowerInvariant();
            return new ExportFileVm(
                Encoding.UTF8.GetBytes(sb.ToString()),
                "text/csv; charset=utf-8",
                $"chalkboard-player-stats-{suffix}.csv");
        });
    }

    private static string Csv(string value) =>
        value.Contains(',') || value.Contains('"') || value.Contains('\n')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;

    private static string F(double val) => val.ToString("0.0", CultureInfo.InvariantCulture);
    private static string FNull(double? val, string fmt = "0.0") => val.HasValue ? val.Value.ToString(fmt, CultureInfo.InvariantCulture) : "";
    private static string FPct(double? ratio) => ratio.HasValue ? (ratio.Value * 100.0).ToString("0.0", CultureInfo.InvariantCulture) : "";
}

public sealed record ExportFunStatsDigestQuery(
    SportKind Sport,
    int? UserId,
    bool FocusOnly) : IQuery<Result<ExportFileVm>>;

public sealed class ExportFunStatsDigestQueryHandler(
    PlayerStatsService statsService,
    NhlStatsService nhlStatsService,
    UserSettingsService settingsService,
    ChalkboardPreferences preferences) : IQueryHandler<ExportFunStatsDigestQuery, Result<ExportFileVm>>
{
    public async ValueTask<Result<ExportFileVm>> Handle(
        ExportFunStatsDigestQuery query,
        CancellationToken cancellationToken)
    {
        await settingsService.GetSettingsAsync(query.UserId, cancellationToken);

        if (query.Sport == SportKind.Nhl)
        {
            var nhlRes = await nhlStatsService.GetFunStatsDataAsync(cancellationToken);
            return nhlRes.Map(data =>
            {
                var nhlFocusOnly = query.FocusOnly && preferences.HasFavoriteNhlTeam;
                var nhlReport = NhlFunStatsEngine.BuildReport(
                    data.Season, data.Skaters, data.Goalies, data.SkaterLogs, data.GoalieLogs,
                    preferences.DefaultNhlTeamAbbreviation, nhlFocusOnly);
                var md = NhlFunStatsEngine.FormatMarkdownDigest(nhlReport);
                var nhlScope = nhlFocusOnly ? preferences.DefaultNhlTeamAbbreviation!.ToLowerInvariant() : "nhl";
                return new ExportFileVm(
                    Encoding.UTF8.GetBytes(md),
                    "text/markdown; charset=utf-8",
                    $"chalkboard-nhl-fun-stats-{nhlScope}.md");
            });
        }

        var playersTask = statsService.GetAllSeasonStatsAsync(cancellationToken);
        var logsTask = statsService.GetAllGameLogsAsync(cancellationToken);
        await Task.WhenAll(playersTask, logsTask);

        var playersRes = await playersTask;
        if (!playersRes.TryGetValue(out var players))
            return Result.Failure<ExportFileVm>(
                playersRes.TryGetError(out var pErr) ? pErr : Error.Failure("Export.Players", "Failed to load player stats."));

        var logsRes = await logsTask;
        if (!logsRes.TryGetValue(out var logs))
            return Result.Failure<ExportFileVm>(
                logsRes.TryGetError(out var lErr) ? lErr : Error.Failure("Export.Logs", "Failed to load game logs."));

        var nbaFocusOnly = query.FocusOnly && preferences.HasFavoriteTeam;
        var report = FunStatsEngine.BuildReport(
            players,
            logs,
            focusTeam: preferences.DefaultTeamAbbreviation,
            focusTeamOnly: nbaFocusOnly);
        var markdown = FunStatsEngine.FormatMarkdownDigest(report);
        var scope = nbaFocusOnly ? preferences.DefaultTeamAbbreviation!.ToLowerInvariant() : "nba";

        return Result.Success(new ExportFileVm(
            Encoding.UTF8.GetBytes(markdown),
            "text/markdown; charset=utf-8",
            $"chalkboard-fun-stats-{scope}.md"));
    }
}
