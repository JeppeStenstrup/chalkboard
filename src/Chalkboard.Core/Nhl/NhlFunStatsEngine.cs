using System.Text;
using Chalkboard.Core.Nba;

namespace Chalkboard.Core.Nhl;

public sealed record NhlFunStatRow(
    int PlayerId,
    string PlayerName,
    string TeamAbbreviation,
    bool IsFocusTeam,
    string PrimaryMetric,
    string StatLine,
    string? Context = null,
    string? GameId = null);

public sealed record NhlFunStatBoard(
    string Id,
    string Title,
    string Subtitle,
    string Category,
    string BadgeText,
    IReadOnlyList<NhlFunStatRow> Rows,
    string? Explanation = null);

public sealed record NhlFunStatsReport(
    string Season,
    string? FocusTeam,
    IReadOnlyList<NhlFunStatBoard> TeamCorner,
    IReadOnlyList<NhlFunStatBoard> SeasonClubs,
    IReadOnlyList<NhlFunStatBoard> SingleGameOddities,
    IReadOnlyList<NhlFunStatBoard> StreaksAndTrends);

public sealed record NhlCustomFinderResult(
    string Headline,
    int FocusTeamMatches,
    IReadOnlyList<NhlFunStatRow> Rows);

public static class NhlFunStatsEngine
{
    public static NhlFunStatsReport BuildReport(
        string season,
        IReadOnlyList<NhlSkaterSeasonDto> skaters,
        IReadOnlyList<NhlGoalieSeasonDto> goalies,
        IReadOnlyList<NhlSkaterGameLogDto> skaterLogs,
        IReadOnlyList<NhlGoalieGameLogDto> goalieLogs,
        string? focusTeam,
        bool focusTeamOnly)
    {
        var hasFocus = !string.IsNullOrWhiteSpace(focusTeam);
        var effectiveFocusOnly = hasFocus && focusTeamOnly;

        var scopedSkaters = effectiveFocusOnly
            ? skaters.Where(s => IsFocus(s.TeamAbbreviation, focusTeam)).ToList()
            : skaters.ToList();
        var scopedGoalies = effectiveFocusOnly
            ? goalies.Where(g => IsFocus(g.TeamAbbreviation, focusTeam)).ToList()
            : goalies.ToList();
        var scopedSkaterLogs = effectiveFocusOnly
            ? skaterLogs.Where(l => IsFocus(l.TeamAbbreviation, focusTeam)).ToList()
            : skaterLogs.ToList();
        var scopedGoalieLogs = effectiveFocusOnly
            ? goalieLogs.Where(l => IsFocus(l.TeamAbbreviation, focusTeam)).ToList()
            : goalieLogs.ToList();

        var teamCorner = new List<NhlFunStatBoard>();
        if (hasFocus)
        {
            var focusSkaters = skaters.Where(s => IsFocus(s.TeamAbbreviation, focusTeam)).ToList();
            var focusLogs = skaterLogs.Where(l => IsFocus(l.TeamAbbreviation, focusTeam)).ToList();
            teamCorner.Add(
                new("nhl_focus_points", $"{focusTeam} Scoring Leaders", "Top point producers on your focus squad.",
                    $"{focusTeam} Corner", "PTS",
                    focusSkaters.OrderByDescending(s => s.Points).ThenByDescending(s => s.Goals).Take(8)
                        .Select(s => new NhlFunStatRow(s.PlayerId, s.PlayerName, s.TeamAbbreviation, true,
                            $"{s.Points} PTS", $"{s.Goals}G • {s.Assists}A • {s.Shots} SOG • {(s.PlusMinus >= 0 ? "+" : "")}{s.PlusMinus}",
                            $"{s.GamesPlayed} GP • {s.AvgToiMinutes:0.0} TOI/G")).ToList()));
            teamCorner.Add(
                new("nhl_focus_best_nights", $"{focusTeam} Best Single-Game Performances", "Highest-scoring single nights by focus skaters.",
                    $"{focusTeam} Corner", "Games",
                    focusLogs.OrderByDescending(l => l.Points).ThenByDescending(l => l.Goals).Take(8)
                        .Select(l => new NhlFunStatRow(l.PlayerId, l.PlayerName, l.TeamAbbreviation, true,
                            $"{l.Points} PTS", $"{l.Goals}G • {l.Assists}A • {l.Shots} SOG",
                            $"{(l.IsHome ? "vs" : "@")} {l.OpponentAbbreviation} • {l.GameDate}", l.GameId)).ToList()));
        }

        var seasonClubs = new List<NhlFunStatBoard>
        {
            new("nhl_snipers", "30+ Goal Snipers (or Top Goal Scorers)", "Pure goal-scoring pace across the league.",
                "Season Clubs", "Goals",
                scopedSkaters.Where(s => s.Goals >= 20 || scopedSkaters.Count <= 30)
                    .OrderByDescending(s => s.Goals).ThenByDescending(s => s.ShootingPct).Take(10)
                    .Select(s => new NhlFunStatRow(s.PlayerId, s.PlayerName, s.TeamAbbreviation, IsFocus(s.TeamAbbreviation, focusTeam),
                        $"{s.Goals} G", $"{s.Shots} SOG • {s.ShootingPct:0.0}% SH% • {s.PowerPlayGoals} PPG",
                        $"{s.GamesPlayed} GP")).ToList()),
            new("nhl_ppg_club", "Point-Per-Game Club (≥ 1.00 P/GP)", "Skaters averaging a point per game or better (min 15 GP).",
                "Season Clubs", "P/GP",
                scopedSkaters.Where(s => s.GamesPlayed >= 15 && (double)s.Points / s.GamesPlayed >= 1.0)
                    .OrderByDescending(s => (double)s.Points / s.GamesPlayed).Take(10)
                    .Select(s => new NhlFunStatRow(s.PlayerId, s.PlayerName, s.TeamAbbreviation, IsFocus(s.TeamAbbreviation, focusTeam),
                        $"{(double)s.Points / s.GamesPlayed:0.00} P/GP", $"{s.Points} PTS ({s.Goals}G, {s.Assists}A)",
                        $"{s.GamesPlayed} GP")).ToList()),
            new("nhl_brick_wall", "Brick Wall Goalies (SV% Leaders)", "Top goaltenders by Save % (min 10 GP).",
                "Season Clubs", "SV%",
                scopedGoalies.Where(g => g.GamesPlayed >= 10)
                    .OrderByDescending(g => g.SavePct).ThenBy(g => g.GoalsAgainstAvg).Take(10)
                    .Select(g => new NhlFunStatRow(g.PlayerId, g.PlayerName, g.TeamAbbreviation, IsFocus(g.TeamAbbreviation, focusTeam),
                        $"{g.SavePct:.000} SV%", $"{g.GoalsAgainstAvg:0.00} GAA • {g.Wins}-{g.Losses}-{g.OtLosses} • {g.Shutouts} SO",
                        $"{g.GamesPlayed} GP")).ToList()),
            new("nhl_ironman", "Ice-Time Workhorses", "Skaters logging the heaviest TOI/G.",
                "Season Clubs", "TOI/G",
                scopedSkaters.Where(s => s.GamesPlayed >= 10)
                    .OrderByDescending(s => s.AvgToiMinutes).Take(10)
                    .Select(s => new NhlFunStatRow(s.PlayerId, s.PlayerName, s.TeamAbbreviation, IsFocus(s.TeamAbbreviation, focusTeam),
                        $"{s.AvgToiMinutes:0.0} m", $"{s.Points} PTS • {s.Position} • {s.AvgShiftsPerGame:0.0} shifts/g",
                        $"{s.GamesPlayed} GP")).ToList())
        };

        var oddities = new List<NhlFunStatBoard>
        {
            new("nhl_hat_tricks", "Hat Tricks & 3+ Goal Nights", "Skaters who lit the lamp 3+ times in a single game.",
                "Single-Game Oddities", "3+ G",
                scopedSkaterLogs.Where(l => l.Goals >= 3)
                    .OrderByDescending(l => l.Goals).ThenByDescending(l => l.Points).Take(10)
                    .Select(l => new NhlFunStatRow(l.PlayerId, l.PlayerName, l.TeamAbbreviation, IsFocus(l.TeamAbbreviation, focusTeam),
                        $"{l.Goals} G", $"{l.Points} PTS • {l.Shots} SOG • {l.ToiMinutes:0.0} TOI",
                        $"{(l.IsHome ? "vs" : "@")} {l.OpponentAbbreviation} • {l.GameDate}", l.GameId)).ToList()),
            new("nhl_goalie_robbery", "40+ Save Goalie Performances", "Netminders standing on their heads under heavy rubber.",
                "Single-Game Oddities", "40+ SV",
                scopedGoalieLogs.Where(g => g.Saves >= 35)
                    .OrderByDescending(g => g.Saves).ThenByDescending(g => g.SavePct).Take(10)
                    .Select(g => new NhlFunStatRow(g.PlayerId, g.PlayerName, g.TeamAbbreviation, IsFocus(g.TeamAbbreviation, focusTeam),
                        $"{g.Saves} SV", $"{g.Saves}/{g.ShotsAgainst} ({g.SavePct:.000}) • {g.GoalsAgainst} GA",
                        $"{(g.IsHome ? "vs" : "@")} {g.OpponentAbbreviation} • {g.GameDate}", g.GameId)).ToList()),
            new("nhl_cardio", "Cardio Skates (18+ TOI, 0 PTS, 0 SOG)", "Heavy minutes on the ice with zero points and zero shots.",
                "Single-Game Oddities", "Cardio",
                scopedSkaterLogs.Where(l => l.ToiMinutes >= 18.0 && l.Points == 0 && l.Shots == 0)
                    .OrderByDescending(l => l.ToiMinutes).Take(10)
                    .Select(l => new NhlFunStatRow(l.PlayerId, l.PlayerName, l.TeamAbbreviation, IsFocus(l.TeamAbbreviation, focusTeam),
                        $"{l.ToiMinutes:0.0} TOI", $"0 G • 0 A • 0 SOG • {(l.PlusMinus >= 0 ? "+" : "")}{l.PlusMinus}",
                        $"{(l.IsHome ? "vs" : "@")} {l.OpponentAbbreviation} • {l.GameDate}", l.GameId)).ToList())
        };

        var streaks = new List<NhlFunStatBoard>
        {
            new("nhl_hot_last5", "Hot Last 5 Games (Points)", "Skaters piling up points over their last 5 logged games.",
                "Streaks & Trends", "L5 PTS",
                BuildLast5HotStreaks(scopedSkaterLogs, focusTeam))
        };

        return new NhlFunStatsReport(season, focusTeam, teamCorner, seasonClubs, oddities, streaks);
    }

    public static NhlCustomFinderResult EvaluateCustomFinder(
        string mode,
        IReadOnlyList<NhlSkaterSeasonDto> skaters,
        IReadOnlyList<NhlGoalieSeasonDto> goalies,
        IReadOnlyList<NhlSkaterGameLogDto> skaterLogs,
        IReadOnlyList<NumericStatRule> rules,
        string? teamFilter,
        string? focusTeam)
    {
        var rows = new List<NhlFunStatRow>();
        if (mode == "goalies")
        {
            var matched = goalies
                .Where(g => string.IsNullOrWhiteSpace(teamFilter) || IsFocus(g.TeamAbbreviation, teamFilter))
                .Where(g => rules.All(r => Matches(NhlStatFieldCatalog.ReadGoalieSeason(g, r.StatKey), r)))
                .OrderByDescending(g => g.Wins).ThenByDescending(g => g.SavePct)
                .Take(100)
                .Select(g => new NhlFunStatRow(g.PlayerId, g.PlayerName, g.TeamAbbreviation, IsFocus(g.TeamAbbreviation, focusTeam),
                    $"{g.SavePct:.000} SV%", $"{g.Wins}-{g.Losses}-{g.OtLosses} • {g.GoalsAgainstAvg:0.00} GAA • {g.Shutouts} SO",
                    $"{g.GamesPlayed} GP"))
                .ToList();
            rows.AddRange(matched);
        }
        else if (mode == "gamelog")
        {
            var matched = skaterLogs
                .Where(l => string.IsNullOrWhiteSpace(teamFilter) || IsFocus(l.TeamAbbreviation, teamFilter))
                .Where(l => rules.All(r => Matches(NhlStatFieldCatalog.ReadSkaterGameLog(l, r.StatKey), r)))
                .OrderByDescending(l => l.Points).ThenByDescending(l => l.Goals)
                .Take(100)
                .Select(l => new NhlFunStatRow(l.PlayerId, l.PlayerName, l.TeamAbbreviation, IsFocus(l.TeamAbbreviation, focusTeam),
                    $"{l.Points} PTS", $"{l.Goals}G • {l.Assists}A • {l.Shots} SOG • {l.ToiMinutes:0.0} TOI",
                    $"{(l.IsHome ? "vs" : "@")} {l.OpponentAbbreviation} • {l.GameDate}", l.GameId))
                .ToList();
            rows.AddRange(matched);
        }
        else
        {
            var matched = skaters
                .Where(s => string.IsNullOrWhiteSpace(teamFilter) || IsFocus(s.TeamAbbreviation, teamFilter))
                .Where(s => rules.All(r => Matches(NhlStatFieldCatalog.ReadSkaterSeason(s, r.StatKey), r)))
                .OrderByDescending(s => s.Points).ThenByDescending(s => s.Goals)
                .Take(100)
                .Select(s => new NhlFunStatRow(s.PlayerId, s.PlayerName, s.TeamAbbreviation, IsFocus(s.TeamAbbreviation, focusTeam),
                    $"{s.Points} PTS", $"{s.Goals}G • {s.Assists}A • {s.Shots} SOG • {s.ShootingPct:0.0}% SH%",
                    $"{s.GamesPlayed} GP"))
                .ToList();
            rows.AddRange(matched);
        }

        var focusCount = rows.Count(r => r.IsFocusTeam);
        var headline = $"{rows.Count} matching entries found ({focusCount} from {focusTeam}).";
        return new NhlCustomFinderResult(headline, focusCount, rows);
    }

    public static string FormatMarkdownDigest(NhlFunStatsReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Chalkboard NHL Fun Stats Digest — {report.Season}");
        sb.AppendLine($"Focus Team: **{report.FocusTeam}**");
        sb.AppendLine();

        foreach (var board in report.TeamCorner.Concat(report.SeasonClubs).Concat(report.SingleGameOddities).Concat(report.StreaksAndTrends))
        {
            sb.AppendLine($"## {board.Title}");
            sb.AppendLine(board.Subtitle);
            sb.AppendLine();
            for (var i = 0; i < board.Rows.Count; i++)
            {
                var r = board.Rows[i];
                sb.AppendLine($"{i + 1}. **{r.PlayerName}** ({r.TeamAbbreviation}) — **{r.PrimaryMetric}** | {r.StatLine}{(string.IsNullOrWhiteSpace(r.Context) ? "" : $" | {r.Context}")}");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static List<NhlFunStatRow> BuildLast5HotStreaks(List<NhlSkaterGameLogDto> logs, string? focusTeam) =>
        logs.GroupBy(l => (l.PlayerId, l.PlayerName, l.TeamAbbreviation))
            .Select(g =>
            {
                var last5 = g.OrderByDescending(x => x.GameDate).Take(5).ToList();
                return new
                {
                    g.Key.PlayerId,
                    g.Key.PlayerName,
                    g.Key.TeamAbbreviation,
                    Count = last5.Count,
                    Pts = last5.Sum(x => x.Points),
                    Goals = last5.Sum(x => x.Goals),
                    Assists = last5.Sum(x => x.Assists),
                    Sog = last5.Sum(x => x.Shots)
                };
            })
            .Where(x => x.Count >= 3 && x.Pts >= 5)
            .OrderByDescending(x => x.Pts).ThenByDescending(x => x.Goals)
            .Take(10)
            .Select(x => new NhlFunStatRow(x.PlayerId, x.PlayerName, x.TeamAbbreviation, IsFocus(x.TeamAbbreviation, focusTeam),
                $"{x.Pts} PTS (L{x.Count})", $"{x.Goals}G • {x.Assists}A • {x.Sog} SOG", $"Last {x.Count} games"))
            .ToList();

    private static bool IsFocus(string team, string? focus) =>
        !string.IsNullOrWhiteSpace(focus) && string.Equals(team, focus, StringComparison.OrdinalIgnoreCase);

    private static bool Matches(double? val, NumericStatRule rule) => val.HasValue && rule.Operator switch
    {
        StatComparisonOperator.GreaterThanOrEqual => val.Value >= rule.Value,
        StatComparisonOperator.LessThanOrEqual => val.Value <= rule.Value,
        StatComparisonOperator.Equal => Math.Abs(val.Value - rule.Value) < 0.001,
        _ => false
    };
}
