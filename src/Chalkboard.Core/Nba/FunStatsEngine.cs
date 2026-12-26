using System.Text;

namespace Chalkboard.Core.Nba;

public sealed record FunStatRow(
    string PlayerName,
    string TeamAbbreviation,
    string PrimaryMetric,
    string StatLine,
    string? Context = null,
    bool IsFocusTeam = false,
    string? GameId = null,
    string? PrimaryMetricTooltip = null);

public sealed record FunStatBoard(
    string Id,
    string Category,
    string Title,
    string Subtitle,
    string BadgeText,
    IReadOnlyList<FunStatRow> Rows,
    string? Explanation = null);

public sealed record CustomStatFinderResult(
    string Headline,
    int TotalMatches,
    int FocusTeamMatches,
    IReadOnlyList<FunStatRow> Rows);

public sealed record FunStatsReport(
    string Season,
    string? FocusTeam,
    IReadOnlyList<FunStatBoard> KnicksCorner,
    IReadOnlyList<FunStatBoard> SeasonClubs,
    IReadOnlyList<FunStatBoard> SingleGameOddities,
    IReadOnlyList<FunStatBoard> StreaksAndTrends);

public static class FunStatsEngine
{
    public static FunStatsReport BuildReport(
        IReadOnlyList<PlayerSeasonStatDto> allPlayers,
        IReadOnlyList<PlayerGameLogDto> allLogs,
        string? focusTeam = null,
        bool focusTeamOnly = false,
        int maxRowsPerBoard = 8)
    {
        var season = allPlayers.FirstOrDefault()?.Season
            ?? allLogs.FirstOrDefault()?.Season
            ?? string.Empty;

        var hasFocus = !string.IsNullOrWhiteSpace(focusTeam);
        var effectiveFocusOnly = hasFocus && focusTeamOnly;

        bool IsFocus(string abbr) =>
            hasFocus && string.Equals(abbr, focusTeam, StringComparison.OrdinalIgnoreCase);

        var scopedPlayers = effectiveFocusOnly
            ? allPlayers.Where(p => IsFocus(p.TeamAbbreviation)).ToList()
            : allPlayers;

        var scopedLogs = effectiveFocusOnly
            ? allLogs.Where(l => IsFocus(l.TeamAbbreviation)).ToList()
            : allLogs;

        var knicksCorner = hasFocus
            ? BuildKnicksCorner(allPlayers, allLogs, focusTeam!, maxRowsPerBoard)
            : (IReadOnlyList<FunStatBoard>)[];
        var seasonClubs = BuildSeasonClubs(scopedPlayers, focusTeam, maxRowsPerBoard);
        var singleGameOddities = BuildSingleGameOddities(scopedLogs, focusTeam, maxRowsPerBoard);
        var streaksAndTrends = BuildStreaksAndTrends(scopedPlayers, scopedLogs, focusTeam, maxRowsPerBoard);

        return new FunStatsReport(
            Season: season,
            FocusTeam: hasFocus ? focusTeam : null,
            KnicksCorner: knicksCorner,
            SeasonClubs: seasonClubs,
            SingleGameOddities: singleGameOddities,
            StreaksAndTrends: streaksAndTrends);
    }

    public static CustomStatFinderResult EvaluateCustomSeasonFinder(
        IReadOnlyList<PlayerSeasonStatDto> players,
        IReadOnlyList<NumericStatRule> rules,
        string? teamFilter = null,
        string? focusTeam = null,
        int minGames = 10,
        int maxRows = 25)
    {
        IEnumerable<PlayerSeasonStatDto> query = players.Where(p => p.GamesPlayed >= minGames);

        if (!string.IsNullOrWhiteSpace(teamFilter))
        {
            query = query.Where(p => string.Equals(p.TeamAbbreviation, teamFilter, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var rule in rules)
        {
            query = query.Where(p => StatFieldCatalog.Matches(p.GetNumericValue(rule.StatKey), rule));
        }

        var primaryKey = rules.FirstOrDefault()?.StatKey ?? "pts";
        var matches = query
            .OrderByDescending(p => p.GetNumericValue(primaryKey) ?? double.MinValue)
            .ThenByDescending(p => p.Pts)
            .ToList();

        var focusMatches = matches.Count(p =>
            string.Equals(p.TeamAbbreviation, focusTeam, StringComparison.OrdinalIgnoreCase));

        var ruleSummary = rules.Count == 0
            ? $"at least {minGames} GP"
            : string.Join(" AND ", rules.Select(r => $"{StatFieldCatalog.GetLabel(r.StatKey)} {r.OperatorSymbol} {r.Value:0.##}"));

        var scopeLabel = string.IsNullOrWhiteSpace(teamFilter) ? "the NBA" : teamFilter.ToUpperInvariant();
        var focusNote = string.IsNullOrWhiteSpace(teamFilter) && focusMatches > 0
            ? $" — including {focusMatches} {focusTeam} player{(focusMatches == 1 ? "" : "s")}"
            : string.Empty;

        var headline = matches.Count == 0
            ? $"No players in {scopeLabel} match {ruleSummary} (min {minGames} GP)."
            : $"{matches.Count} player{(matches.Count == 1 ? "" : "s")} in {scopeLabel}{focusNote} average {ruleSummary}.";

        var rows = matches
            .Take(maxRows)
            .Select(p => new FunStatRow(
                PlayerName: p.PlayerName,
                TeamAbbreviation: p.TeamAbbreviation,
                PrimaryMetric: $"{p.Pts:0.0} PPG",
                StatLine: $"{p.Reb:0.0} REB • {p.Ast:0.0} AST • {FormatPct(p.FgPct)}/{FormatPct(p.Fg3Pct)}/{FormatPct(p.FtPct)}",
                Context: $"{p.GamesPlayed} GP • {p.MinutesPerGame:0.0} MPG • TS {FormatPct(p.TsPct)}",
                IsFocusTeam: string.Equals(p.TeamAbbreviation, focusTeam, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        return new CustomStatFinderResult(headline, matches.Count, focusMatches, rows);
    }

    public static CustomStatFinderResult EvaluateCustomGameLogFinder(
        IReadOnlyList<PlayerGameLogDto> logs,
        IReadOnlyList<NumericStatRule> rules,
        string? teamFilter = null,
        string? focusTeam = null,
        int maxRows = 25)
    {
        IEnumerable<PlayerGameLogDto> query = logs;

        if (!string.IsNullOrWhiteSpace(teamFilter))
        {
            query = query.Where(l => string.Equals(l.TeamAbbreviation, teamFilter, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var rule in rules)
        {
            query = query.Where(l => StatFieldCatalog.Matches(l.GetNumericValue(rule.StatKey), rule));
        }

        var primaryKey = rules.FirstOrDefault()?.StatKey ?? "gmsc";
        var matches = query
            .OrderByDescending(l => l.GetNumericValue(primaryKey) ?? double.MinValue)
            .ThenByDescending(l => l.GameScore)
            .ToList();

        var focusMatches = matches.Count(l =>
            string.Equals(l.TeamAbbreviation, focusTeam, StringComparison.OrdinalIgnoreCase));

        var ruleSummary = rules.Count == 0
            ? "any box score"
            : string.Join(" AND ", rules.Select(r => $"{StatFieldCatalog.GetLabel(r.StatKey)} {r.OperatorSymbol} {r.Value:0.##}"));

        var scopeLabel = string.IsNullOrWhiteSpace(teamFilter) ? "the NBA" : teamFilter.ToUpperInvariant();
        var focusNote = string.IsNullOrWhiteSpace(teamFilter) && focusMatches > 0
            ? $" — including {focusMatches} by {focusTeam}"
            : string.Empty;

        var headline = matches.Count == 0
            ? $"No single-game performances in {scopeLabel} match {ruleSummary}."
            : $"{matches.Count} single-game performance{(matches.Count == 1 ? "" : "s")} in {scopeLabel}{focusNote} recorded {ruleSummary}.";

        var rows = matches
            .Take(maxRows)
            .Select(l => new FunStatRow(
                PlayerName: l.PlayerName,
                TeamAbbreviation: l.TeamAbbreviation,
                PrimaryMetric: $"{l.Pts} PTS (GmSc {l.GameScore:0.0})",
                StatLine: $"{l.Reb} REB • {l.Ast} AST • {l.Stl} STL • {l.Blk} BLK • {l.Tov} TOV",
                Context: $"{l.GameDate} • {l.Matchup} ({l.WinLoss ?? "—"}) • {l.Minutes:0}m",
                IsFocusTeam: string.Equals(l.TeamAbbreviation, focusTeam, StringComparison.OrdinalIgnoreCase),
                GameId: l.GameId,
                PrimaryMetricTooltip: $"{l.Pts} Points • Hollinger Game Score {l.GameScore:0.0}"))
            .ToList();

        return new CustomStatFinderResult(headline, matches.Count, focusMatches, rows);
    }

    public static string FormatMarkdownDigest(FunStatsReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Chalkboard Fun Stats & Records Digest ({report.Season})");
        sb.AppendLine($"_Focus Team: {report.FocusTeam} • Generated {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC_");
        sb.AppendLine();

        AppendSection(sb, $"{report.FocusTeam} Corner", report.KnicksCorner);
        AppendSection(sb, "Season Clubs & Outliers", report.SeasonClubs);
        AppendSection(sb, "Single-Game Records & Oddities", report.SingleGameOddities);
        AppendSection(sb, "Streaks & Trends", report.StreaksAndTrends);

        return sb.ToString();
    }

    private static void AppendSection(StringBuilder sb, string heading, IReadOnlyList<FunStatBoard> boards)
    {
        if (boards.Count == 0)
        {
            return;
        }

        sb.AppendLine($"## {heading}");
        sb.AppendLine();
        foreach (var board in boards)
        {
            sb.AppendLine($"### {board.Title}");
            sb.AppendLine($"_{board.Subtitle}_");
            sb.AppendLine();
            if (board.Rows.Count == 0)
            {
                sb.AppendLine("- No qualifying entries yet.");
            }
            else
            {
                foreach (var row in board.Rows)
                {
                    var ctx = string.IsNullOrWhiteSpace(row.Context) ? "" : $" ({row.Context})";
                    sb.AppendLine($"- **{row.PlayerName} ({row.TeamAbbreviation})** — **{row.PrimaryMetric}** | {row.StatLine}{ctx}");
                }
            }

            sb.AppendLine();
        }
    }

    private static IReadOnlyList<FunStatBoard> BuildKnicksCorner(
        IReadOnlyList<PlayerSeasonStatDto> allPlayers,
        IReadOnlyList<PlayerGameLogDto> allLogs,
        string focusTeam,
        int maxRows)
    {
        var boards = new List<FunStatBoard>();
        var focusPlayers = allPlayers
            .Where(p => string.Equals(p.TeamAbbreviation, focusTeam, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Pts)
            .ToList();

        var qualifiedLeague = allPlayers.Where(p => p.GamesPlayed >= 10).ToList();

        if (focusPlayers.Count > 0)
        {
            var leaderRows = focusPlayers
                .Take(maxRows)
                .Select(p =>
                {
                    var ptsRank = RankInPool(qualifiedLeague, p.PlayerId, "pts");
                    var minRank = RankInPool(qualifiedLeague, p.PlayerId, "min");
                    var clutchRank = RankInPool(qualifiedLeague, p.PlayerId, "clutch_pts");
                    var rankBits = new List<string>();
                    if (ptsRank > 0) rankBits.Add($"#{ptsRank} NBA PPG");
                    if (minRank > 0 && minRank <= 25) rankBits.Add($"#{minRank} NBA MPG");
                    if (clutchRank > 0 && clutchRank <= 20) rankBits.Add($"#{clutchRank} NBA Clutch");

                    return new FunStatRow(
                        PlayerName: p.PlayerName,
                        TeamAbbreviation: p.TeamAbbreviation,
                        PrimaryMetric: $"{p.Pts:0.0} PPG",
                        StatLine: $"{p.Reb:0.0} REB • {p.Ast:0.0} AST • {p.MinutesPerGame:0.0} MPG • TS {FormatPct(p.TsPct)}",
                        Context: rankBits.Count > 0 ? string.Join(" • ", rankBits) : $"{p.GamesPlayed} GP",
                        IsFocusTeam: true);
                })
                .ToList();

            boards.Add(new FunStatBoard(
                Id: "knicks-leaders",
                Category: "Knicks Corner",
                Title: $"{focusTeam} Core & League Ranks",
                Subtitle: $"Top {focusTeam} contributors paired with their league-wide rankings (min 10 GP).",
                BadgeText: $"{focusPlayers.Count} Players",
                Rows: leaderRows,
                Explanation: $"Ranks {focusTeam} rotation players against all NBA players with at least 10 games played in Points (PPG), Minutes (MPG), and Clutch scoring."));
        }

        // Thibs Minutes Watch (40+ minute games across the league, highlighting NYK)
        var fortyMinCounts = allLogs
            .Where(l => l.Minutes >= 40.0)
            .GroupBy(l => (l.PlayerId, l.PlayerName, l.TeamAbbreviation))
            .Select(g => new
            {
                g.Key.PlayerName,
                g.Key.TeamAbbreviation,
                Count = g.Count(),
                MaxMin = g.Max(x => x.Minutes),
                AvgPts = g.Average(x => x.Pts)
            })
            .OrderByDescending(x => x.Count)
            .ThenByDescending(x => x.MaxMin)
            .Take(maxRows)
            .Select(x => new FunStatRow(
                PlayerName: x.PlayerName,
                TeamAbbreviation: x.TeamAbbreviation,
                PrimaryMetric: $"{x.Count}× 40m+",
                StatLine: $"High {x.MaxMin:0.0} MIN • {x.AvgPts:0.0} PPG in 40m+ games",
                Context: "Ironman Watch",
                IsFocusTeam: string.Equals(x.TeamAbbreviation, focusTeam, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (fortyMinCounts.Count > 0)
        {
            boards.Add(new FunStatBoard(
                Id: "thibs-minutes-watch",
                Category: "Knicks Corner",
                Title: "Thibs Minutes Watch (40+ Min Games)",
                Subtitle: "League leaders in 40+ minute marathon appearances this season.",
                BadgeText: "Ironmen",
                Rows: fortyMinCounts,
                Explanation: "Counts how many games each player logged 40 or more minutes on the court (out of 48 regulation minutes)."));
        }
        else if (allPlayers.Count > 0)
        {
            var mpgIronmen = allPlayers
                .Where(p => p.GamesPlayed >= 10)
                .OrderByDescending(p => p.MinutesPerGame)
                .Take(maxRows)
                .Select(p => new FunStatRow(
                    PlayerName: p.PlayerName,
                    TeamAbbreviation: p.TeamAbbreviation,
                    PrimaryMetric: $"{p.MinutesPerGame:0.0} MPG",
                    StatLine: $"{p.TotalMinutes:N0} total min in {p.GamesPlayed} GP • {p.Pts:0.0} PPG",
                    Context: "MPG Leader",
                    IsFocusTeam: string.Equals(p.TeamAbbreviation, focusTeam, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            boards.Add(new FunStatBoard(
                Id: "thibs-minutes-watch",
                Category: "Knicks Corner",
                Title: "Thibs Minutes Watch (MPG Leaders)",
                Subtitle: "Heaviest nightly workloads across the NBA (min 10 GP).",
                BadgeText: "Ironmen",
                Rows: mpgIronmen,
                Explanation: "Tracks the players averaging the most Minutes Per Game (MPG) across the season (minimum 10 games played)."));
        }

        // Knicks Single-Game Highs
        var focusLogs = allLogs
            .Where(l => string.Equals(l.TeamAbbreviation, focusTeam, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (focusLogs.Count > 0)
        {
            var topFocusGames = focusLogs
                .OrderByDescending(l => l.GameScore)
                .Take(maxRows)
                .Select(l => new FunStatRow(
                    PlayerName: l.PlayerName,
                    TeamAbbreviation: l.TeamAbbreviation,
                    PrimaryMetric: $"{l.Pts} PTS (GmSc {l.GameScore:0.0})",
                    StatLine: $"{l.Reb} REB • {l.Ast} AST • {l.Fg3m}/{l.Fg3a} 3PT • {FormatSignedInt(l.PlusMinus)}",
                    Context: $"{l.GameDate} • {l.Matchup} ({l.WinLoss ?? "—"})",
                    IsFocusTeam: true,
                    GameId: l.GameId,
                    PrimaryMetricTooltip: $"{l.Pts} Points • Hollinger Game Score {l.GameScore:0.0}"))
                .ToList();

            boards.Add(new FunStatBoard(
                Id: "knicks-single-game-highs",
                Category: "Knicks Corner",
                Title: $"{focusTeam} Single-Game Masterpieces",
                Subtitle: $"Highest Hollinger Game Score nights by a {focusTeam} player this season.",
                BadgeText: "Top Nights",
                Rows: topFocusGames,
                Explanation: "Hollinger Game Score (GmSc) is a single-number summary of a player's box-score impact (~10 is average, 40+ is historic). Click any game line to open the full recap."));
        }

        return boards;
    }

    private static IReadOnlyList<FunStatBoard> BuildSeasonClubs(
        IReadOnlyList<PlayerSeasonStatDto> players,
        string? focusTeam,
        int maxRows)
    {
        var boards = new List<FunStatBoard>();
        var qualified = players.Where(p => p.GamesPlayed >= 15 && p.MinutesPerGame >= 15).ToList();
        if (qualified.Count == 0)
        {
            qualified = players.ToList();
        }

        bool IsFocus(PlayerSeasonStatDto p) =>
            string.Equals(p.TeamAbbreviation, focusTeam, StringComparison.OrdinalIgnoreCase);

        // 1. 50/40/90 Club & Near Misses
        var club504090 = qualified
            .Where(p => (p.FgPct ?? 0) >= 0.48 && (p.Fg3Pct ?? 0) >= 0.38 && (p.FtPct ?? 0) >= 0.88 && p.Fga >= 5)
            .OrderByDescending(p => (p.FgPct ?? 0) >= 0.50 && (p.Fg3Pct ?? 0) >= 0.40 && (p.FtPct ?? 0) >= 0.90)
            .ThenByDescending(p => p.Pts)
            .Take(maxRows)
            .Select(p =>
            {
                var exact = (p.FgPct ?? 0) >= 0.50 && (p.Fg3Pct ?? 0) >= 0.40 && (p.FtPct ?? 0) >= 0.90;
                return new FunStatRow(
                    PlayerName: p.PlayerName,
                    TeamAbbreviation: p.TeamAbbreviation,
                    PrimaryMetric: $"{FormatPct(p.FgPct)}/{FormatPct(p.Fg3Pct)}/{FormatPct(p.FtPct)}",
                    StatLine: $"{p.Pts:0.0} PPG • TS {FormatPct(p.TsPct)}",
                    Context: exact ? "Exact 50/40/90" : "Near Miss (48/38/88+)",
                    IsFocusTeam: IsFocus(p),
                    PrimaryMetricTooltip: $"FG% {FormatPct(p.FgPct)} / 3P% {FormatPct(p.Fg3Pct)} / FT% {FormatPct(p.FtPct)} (Field Goal / 3-Point / Free Throw percentages)");
            })
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "club-50-40-90",
            Category: "Season Clubs",
            Title: "50 / 40 / 90 Club (& Near Misses)",
            Subtitle: "Elite shooting splits (min 15 GP, 5 FGA/g; includes 48/38/88+ near misses).",
            BadgeText: $"{club504090.Count} Qualified",
            Rows: club504090,
            Explanation: "The gold standard of shooting efficiency: 50%+ Field Goal % (FG%), 40%+ Three-Point % (3P%), and 90%+ Free Throw % (FT%) in a season (minimum 15 games and 5 FGA per game)."));

        // 2. 25/5/5 All-Around Club
        var club2555 = qualified
            .Where(p => p.Pts >= 25.0 && p.Reb >= 5.0 && p.Ast >= 5.0)
            .OrderByDescending(p => p.Pts + p.Reb + p.Ast)
            .Take(maxRows)
            .Select(p => new FunStatRow(
                PlayerName: p.PlayerName,
                TeamAbbreviation: p.TeamAbbreviation,
                PrimaryMetric: $"{p.Pts:0.0} / {p.Reb:0.0} / {p.Ast:0.0}",
                StatLine: $"TS {FormatPct(p.TsPct)} • USG {FormatPct(p.UsgPct)} • {p.TripleDoubles} TD3",
                Context: $"{p.GamesPlayed} GP",
                IsFocusTeam: IsFocus(p),
                PrimaryMetricTooltip: $"{p.Pts:0.0} Points / {p.Reb:0.0} Rebounds / {p.Ast:0.0} Assists per game"))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "club-25-5-5",
            Category: "Season Clubs",
            Title: "25 / 5 / 5 All-Around Club",
            Subtitle: "Do-it-all engines averaging at least 25 PTS, 5 REB, and 5 AST.",
            BadgeText: $"{club2555.Count} Players",
            Rows: club2555,
            Explanation: "Players averaging at least 25 Points (PPG), 5 Rebounds (RPG), and 5 Assists (APG) per game — a benchmark for primary offensive engines."));

        // 3. Clutch Kings
        var clutchKings = qualified
            .Where(p => (p.ClutchGp ?? 0) >= 5 && (p.ClutchPts ?? 0) > 0)
            .OrderByDescending(p => p.ClutchPts)
            .Take(maxRows)
            .Select(p => new FunStatRow(
                PlayerName: p.PlayerName,
                TeamAbbreviation: p.TeamAbbreviation,
                PrimaryMetric: $"{p.ClutchPts:0.0} Clutch PPG",
                StatLine: $"Clutch FG {FormatPct(p.ClutchFgPct)} • 3P {FormatPct(p.ClutchFg3Pct)} • +/- {FormatSignedNullable(p.ClutchPlusMinus)}",
                Context: $"{p.ClutchGp} Clutch GP",
                IsFocusTeam: IsFocus(p)))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "clutch-kings",
            Category: "Season Clubs",
            Title: "Clutch Time Kings",
            Subtitle: "Top scorers in the last 5 minutes with score within 5 points (min 5 Clutch GP).",
            BadgeText: "Last 5m ≤5",
            Rows: clutchKings,
            Explanation: "Clutch time is defined by the NBA as the final 5 minutes of the 4th quarter or overtime when the score margin is 5 points or fewer."));

        // 4. Ethical Hoopers (High PPG, Low FTA/FGA)
        var ethicalHoopers = qualified
            .Where(p => p.Pts >= 15.0 && p.Fga >= 10.0)
            .OrderBy(p => p.FtaPerFga)
            .ThenByDescending(p => p.Pts)
            .Take(maxRows)
            .Select(p => new FunStatRow(
                PlayerName: p.PlayerName,
                TeamAbbreviation: p.TeamAbbreviation,
                PrimaryMetric: $"{p.FtaPerFga:0.00} FTA/FGA",
                StatLine: $"{p.Pts:0.0} PPG on just {p.Fta:0.0} FTA/g • eFG {FormatPct(p.EfgPct)}",
                Context: "Pure Buckets",
                IsFocusTeam: IsFocus(p),
                PrimaryMetricTooltip: $"{p.FtaPerFga:0.00} Free Throw Attempts per Field Goal Attempt — lower means scoring without relying on fouls"))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "ethical-hoopers",
            Category: "Season Clubs",
            Title: "Ethical Hoopers (Lowest FTA/FGA)",
            Subtitle: "15+ PPG scorers getting buckets without living at the free-throw line.",
            BadgeText: "No Whistle Needed",
            Rows: ethicalHoopers,
            Explanation: "Measures Free Throw Rate (FTA divided by FGA). Players at the top score 15+ PPG with the fewest free throws per shot attempt."));

        // 5. Stocks Monsters (STL + BLK)
        var stocks = qualified
            .OrderByDescending(p => p.Stocks)
            .Take(maxRows)
            .Select(p => new FunStatRow(
                PlayerName: p.PlayerName,
                TeamAbbreviation: p.TeamAbbreviation,
                PrimaryMetric: $"{p.Stocks:0.0} STOCKS",
                StatLine: $"{p.Stl:0.0} STL + {p.Blk:0.0} BLK • DefRtg {FormatNum(p.DefRating)}",
                Context: $"{p.MinutesPerGame:0.0} MPG",
                IsFocusTeam: IsFocus(p),
                PrimaryMetricTooltip: $"{p.Stl:0.0} Steals + {p.Blk:0.0} Blocks = {p.Stocks:0.0} defensive disruption events per game"))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "stocks-monsters",
            Category: "Season Clubs",
            Title: "Stocks Monsters (STL + BLK)",
            Subtitle: "Defensive disruptors piling up combined steals and blocks per game.",
            BadgeText: "Defense",
            Rows: stocks,
            Explanation: "'Stocks' = Steals (STL) + Blocks (BLK) combined per game, highlighting players who create the most defensive disruption events."));

        // 6. Undrafted & 2nd-Round Gems
        var draftSteals = qualified
            .Where(p => p.IsUndrafted || string.Equals(p.DraftRound, "2", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Pts)
            .Take(maxRows)
            .Select(p => new FunStatRow(
                PlayerName: p.PlayerName,
                TeamAbbreviation: p.TeamAbbreviation,
                PrimaryMetric: $"{p.Pts:0.0} PPG",
                StatLine: $"{p.Reb:0.0} REB • {p.Ast:0.0} AST • TS {FormatPct(p.TsPct)}",
                Context: p.IsUndrafted ? "Undrafted" : $"2nd Rd (#{p.DraftNumber ?? "?"})",
                IsFocusTeam: IsFocus(p)))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "draft-steals",
            Category: "Season Clubs",
            Title: "Undrafted & 2nd-Round Gems",
            Subtitle: "Highest-scoring players drafted in Round 2 or undrafted.",
            BadgeText: "Value Picks",
            Rows: draftSteals,
            Explanation: "Highlights top-scoring NBA contributors who were either selected in the 2nd round of the draft or went completely undrafted."));

        // 7. Best Ball Security (AST/TO)
        var ballSecurity = qualified
            .Where(p => p.Ast >= 4.0 && p.AstToRatio.HasValue)
            .OrderByDescending(p => p.AstToRatio)
            .Take(maxRows)
            .Select(p => new FunStatRow(
                PlayerName: p.PlayerName,
                TeamAbbreviation: p.TeamAbbreviation,
                PrimaryMetric: $"{p.AstToRatio:0.00} AST/TO",
                StatLine: $"{p.Ast:0.0} AST vs {p.Tov:0.0} TOV • {p.Pts:0.0} PPG",
                Context: $"{p.GamesPlayed} GP",
                IsFocusTeam: IsFocus(p),
                PrimaryMetricTooltip: $"{p.Ast:0.0} Assists divided by {p.Tov:0.0} Turnovers per game ({p.AstToRatio:0.00} ratio)"))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "ball-security",
            Category: "Season Clubs",
            Title: "Point Gods (Best AST/TO Ratio)",
            Subtitle: "Playmakers averaging 4+ APG with the cleanest ball security.",
            BadgeText: "4+ APG",
            Rows: ballSecurity,
            Explanation: "Assist-to-Turnover Ratio (AST ÷ TOV) for players averaging at least 4 assists per game. Higher means more playmaking with fewer giveaways."));

        return boards;
    }

    private static IReadOnlyList<FunStatBoard> BuildSingleGameOddities(
        IReadOnlyList<PlayerGameLogDto> logs,
        string? focusTeam,
        int maxRows)
    {
        if (logs.Count == 0)
        {
            return [];
        }

        bool IsFocus(PlayerGameLogDto l) =>
            string.Equals(l.TeamAbbreviation, focusTeam, StringComparison.OrdinalIgnoreCase);

        var boards = new List<FunStatBoard>();

        // 1. Highest Hollinger Game Scores
        var topGmSc = logs
            .OrderByDescending(l => l.GameScore)
            .Take(maxRows)
            .Select(l => new FunStatRow(
                PlayerName: l.PlayerName,
                TeamAbbreviation: l.TeamAbbreviation,
                PrimaryMetric: $"{l.GameScore:0.0} GmSc",
                StatLine: $"{l.Pts} PTS • {l.Reb} REB • {l.Ast} AST • {l.Fgm}/{l.Fga} FG",
                Context: $"{l.GameDate} • {l.Matchup} ({l.WinLoss ?? "—"})",
                IsFocusTeam: IsFocus(l),
                GameId: l.GameId,
                PrimaryMetricTooltip: $"Hollinger Game Score {l.GameScore:0.0} (~10 is average, 40+ is historic)"))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "top-game-scores",
            Category: "Single-Game Oddities",
            Title: "Highest Hollinger Game Scores",
            Subtitle: "Most dominant individual box-score performances of the season.",
            BadgeText: "Season Highs",
            Rows: topGmSc,
            Explanation: "John Hollinger's Game Score (GmSc) combines points, shooting efficiency, rebounds, assists, steals, blocks, fouls, and turnovers into one number (~10 is average, 40+ is historic). Click any game line to open its recap."));

        // 2. Sombor Doubles (Missed a triple-double by 1 REB or 1 AST)
        var somborDoubles = logs
            .Where(l =>
                l.Pts >= 10
                && ((l.Reb >= 10 && l.Ast == 9) || (l.Ast >= 10 && l.Reb == 9)))
            .OrderByDescending(l => l.GameScore)
            .Take(maxRows)
            .Select(l => new FunStatRow(
                PlayerName: l.PlayerName,
                TeamAbbreviation: l.TeamAbbreviation,
                PrimaryMetric: $"{l.Pts} / {l.Reb} / {l.Ast}",
                StatLine: l.Ast == 9 ? "1 assist shy of a triple-double" : "1 rebound shy of a triple-double",
                Context: $"{l.GameDate} • {l.Matchup}",
                IsFocusTeam: IsFocus(l),
                GameId: l.GameId,
                PrimaryMetricTooltip: $"{l.Pts} Points / {l.Reb} Rebounds / {l.Ast} Assists"))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "sombor-doubles",
            Category: "Single-Game Oddities",
            Title: "Sombor Doubles (1 Shy of a Triple-Double)",
            Subtitle: "Games with 10+ PTS and 10+ in REB/AST while finishing with exactly 9 in the other.",
            BadgeText: $"{somborDoubles.Count} Found",
            Rows: somborDoubles,
            Explanation: "Named after Nikola Jokić's hometown (Sombor, Serbia), a Sombor Double is finishing 1 rebound or 1 assist shy of a triple-double."));

        // 3. Zero-Turnover Masterpieces
        var zeroTov = logs
            .Where(l => l.Tov == 0 && (l.Pts >= 25 || l.Ast >= 10))
            .OrderByDescending(l => l.GameScore)
            .Take(maxRows)
            .Select(l => new FunStatRow(
                PlayerName: l.PlayerName,
                TeamAbbreviation: l.TeamAbbreviation,
                PrimaryMetric: $"{l.Pts} PTS / {l.Ast} AST / 0 TOV",
                StatLine: $"{l.Reb} REB • {l.Fgm}/{l.Fga} FG • {FormatSignedInt(l.PlusMinus)}",
                Context: $"{l.GameDate} • {l.Matchup}",
                IsFocusTeam: IsFocus(l),
                GameId: l.GameId,
                PrimaryMetricTooltip: $"{l.Pts} Points, {l.Ast} Assists, and 0 Turnovers"))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "zero-tov-masterpieces",
            Category: "Single-Game Oddities",
            Title: "Zero-Turnover Masterpieces",
            Subtitle: "25+ PTS or 10+ AST games without committing a single turnover.",
            BadgeText: "0 TOV",
            Rows: zeroTov,
            Explanation: "Single-game performances with 25+ Points or 10+ Assists while committing zero turnovers."));

        // 4. Perfect Shooting Nights
        var perfectNights = logs
            .Where(l => (l.Fga >= 6 && l.Fgm == l.Fga) || (l.Fg3a >= 5 && l.Fg3m == l.Fg3a))
            .OrderByDescending(l => l.Pts)
            .Take(maxRows)
            .Select(l => new FunStatRow(
                PlayerName: l.PlayerName,
                TeamAbbreviation: l.TeamAbbreviation,
                PrimaryMetric: l.Fga >= 6 && l.Fgm == l.Fga
                    ? $"{l.Fgm}/{l.Fga} FG (100%)"
                    : $"{l.Fg3m}/{l.Fg3a} 3PT (100%)",
                StatLine: $"{l.Pts} PTS • {l.Reb} REB • {l.Ast} AST",
                Context: $"{l.GameDate} • {l.Matchup}",
                IsFocusTeam: IsFocus(l),
                GameId: l.GameId))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "perfect-shooting",
            Category: "Single-Game Oddities",
            Title: "Perfect Shooting Nights",
            Subtitle: "100% FG on 6+ attempts or 100% from 3PT on 5+ attempts.",
            BadgeText: "100%",
            Rows: perfectNights,
            Explanation: "Games where a player did not miss a single Field Goal (6+ attempts) or a single 3-Pointer (5+ attempts)."));

        // 5. 5x5 & 20/20 Monsters
        var rareMonsters = logs
            .Where(l =>
                (l.Pts >= 5 && l.Reb >= 5 && l.Ast >= 5 && l.Stl >= 5 && l.Blk >= 5)
                || (l.Pts >= 20 && (l.Reb >= 20 || l.Ast >= 20)))
            .OrderByDescending(l => l.GameScore)
            .Take(maxRows)
            .Select(l =>
            {
                var is5x5 = l.Pts >= 5 && l.Reb >= 5 && l.Ast >= 5 && l.Stl >= 5 && l.Blk >= 5;
                return new FunStatRow(
                    PlayerName: l.PlayerName,
                    TeamAbbreviation: l.TeamAbbreviation,
                    PrimaryMetric: is5x5 ? "5×5 GAME" : $"{l.Pts} / {l.Reb} / {l.Ast}",
                    StatLine: $"{l.Pts} PTS • {l.Reb} REB • {l.Ast} AST • {l.Stl} STL • {l.Blk} BLK",
                    Context: $"{l.GameDate} • {l.Matchup}",
                    IsFocusTeam: IsFocus(l),
                    GameId: l.GameId,
                    PrimaryMetricTooltip: is5x5
                        ? "At least 5 in all 5 major categories: Points, Rebounds, Assists, Steals, and Blocks"
                        : $"{l.Pts} Points / {l.Reb} Rebounds / {l.Ast} Assists");
            })
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "rare-monsters",
            Category: "Single-Game Oddities",
            Title: "5×5 & 20/20 Monsters",
            Subtitle: "Ultra-rare 5x5 box scores and 20-point / 20-rebound or 20-assist nights.",
            BadgeText: "Rare Feats",
            Rows: rareMonsters,
            Explanation: "A 5×5 is 5+ in PTS, REB, AST, STL, and BLK; a 20/20 is 20+ PTS paired with 20+ REB or 20+ AST."));

        // 6. The Cardio Game (Tony Snell Special)
        var cardioGames = logs
            .Where(l => l.Minutes >= 25.0 && (l.Pts + l.Reb + l.Ast + l.Stl + l.Blk) <= 2)
            .OrderBy(l => l.Pts + l.Reb + l.Ast + l.Stl + l.Blk)
            .ThenByDescending(l => l.Minutes)
            .Take(maxRows)
            .Select(l => new FunStatRow(
                PlayerName: l.PlayerName,
                TeamAbbreviation: l.TeamAbbreviation,
                PrimaryMetric: $"{l.Minutes:0}m • {l.Pts}/{l.Reb}/{l.Ast}/{l.Stl}/{l.Blk}",
                StatLine: $"{l.Fgm}/{l.Fga} FG • {FormatSignedInt(l.PlusMinus)} +/- • Pure Cardio",
                Context: $"{l.GameDate} • {l.Matchup}",
                IsFocusTeam: IsFocus(l),
                GameId: l.GameId,
                PrimaryMetricTooltip: $"{l.Minutes:0} Minutes • {l.Pts} PTS / {l.Reb} REB / {l.Ast} AST / {l.Stl} STL / {l.Blk} BLK"))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "cardio-games",
            Category: "Single-Game Oddities",
            Title: "The Cardio Game (Tony Snell Special)",
            Subtitle: "25+ minutes played with 2 or fewer combined PTS + REB + AST + STL + BLK.",
            BadgeText: "Just Running",
            Rows: cardioGames,
            Explanation: "Games with 25+ minutes on the floor but 2 or fewer combined Points, Rebounds, Assists, Steals, and Blocks."));

        // 7. High-Scoring Losses & Stealth Impact Wins
        var highScoringLosses = logs
            .Where(l => string.Equals(l.WinLoss, "L", StringComparison.OrdinalIgnoreCase) && l.Pts >= 35)
            .OrderByDescending(l => l.Pts)
            .Take(maxRows)
            .Select(l => new FunStatRow(
                PlayerName: l.PlayerName,
                TeamAbbreviation: l.TeamAbbreviation,
                PrimaryMetric: $"{l.Pts} PTS (L)",
                StatLine: $"{l.Reb} REB • {l.Ast} AST • {l.Fgm}/{l.Fga} FG • {FormatSignedInt(l.PlusMinus)}",
                Context: $"{l.GameDate} • {l.Matchup}",
                IsFocusTeam: IsFocus(l),
                GameId: l.GameId))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "high-scoring-losses",
            Category: "Single-Game Oddities",
            Title: "Despite the Loss (35+ PTS in a Defeat)",
            Subtitle: "Biggest scoring explosions that still ended on the wrong side of the scoreboard.",
            BadgeText: "Tough L",
            Rows: highScoringLosses,
            Explanation: "Players who scored 35+ points in a single game despite their team losing."));

        return boards;
    }

    private static IReadOnlyList<FunStatBoard> BuildStreaksAndTrends(
        IReadOnlyList<PlayerSeasonStatDto> players,
        IReadOnlyList<PlayerGameLogDto> logs,
        string? focusTeam,
        int maxRows)
    {
        if (logs.Count == 0)
        {
            return [];
        }

        var boards = new List<FunStatBoard>();
        var logsByPlayer = logs
            .GroupBy(l => l.PlayerId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(x => x.GameDate, StringComparer.Ordinal).ThenBy(x => x.GameId, StringComparer.Ordinal).ToList());

        bool IsFocus(string abbr) =>
            string.Equals(abbr, focusTeam, StringComparison.OrdinalIgnoreCase);

        // 1. Longest 20+ Pt Streaks
        var twentyPtStreaks = logsByPlayer.Values
            .Select(list =>
            {
                var best = LongestStreak(list, l => l.Pts >= 20);
                var latest = list[^1];
                return (latest.PlayerName, latest.TeamAbbreviation, Best: best, Games: list.Count);
            })
            .Where(x => x.Best >= 3)
            .OrderByDescending(x => x.Best)
            .Take(maxRows)
            .Select(x => new FunStatRow(
                PlayerName: x.PlayerName,
                TeamAbbreviation: x.TeamAbbreviation,
                PrimaryMetric: $"{x.Best} Straight",
                StatLine: $"Consecutive 20+ point games (out of {x.Games} logged)",
                Context: "Scoring Streak",
                IsFocusTeam: IsFocus(x.TeamAbbreviation)))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "streak-20-pts",
            Category: "Streaks & Trends",
            Title: "Longest 20+ Point Streaks",
            Subtitle: "Most consecutive games scoring at least 20 points this season.",
            BadgeText: "Streaks",
            Rows: twentyPtStreaks,
            Explanation: "Counts each player's longest uninterrupted run of consecutive games with 20 or more points."));

        // 2. Longest Double-Double Streaks
        var ddStreaks = logsByPlayer.Values
            .Select(list =>
            {
                var best = LongestStreak(list, IsDoubleDouble);
                var latest = list[^1];
                return (latest.PlayerName, latest.TeamAbbreviation, Best: best, TotalDd: list.Count(IsDoubleDouble));
            })
            .Where(x => x.Best >= 3)
            .OrderByDescending(x => x.Best)
            .Take(maxRows)
            .Select(x => new FunStatRow(
                PlayerName: x.PlayerName,
                TeamAbbreviation: x.TeamAbbreviation,
                PrimaryMetric: $"{x.Best} Straight DD",
                StatLine: $"{x.TotalDd} total double-doubles this season",
                Context: "Double-Double Streak",
                IsFocusTeam: IsFocus(x.TeamAbbreviation)))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "streak-dd",
            Category: "Streaks & Trends",
            Title: "Longest Double-Double Streaks",
            Subtitle: "Most consecutive double-double performances this season.",
            BadgeText: "Consistency",
            Rows: ddStreaks,
            Explanation: "A Double-Double is reaching 10+ in at least two of Points, Rebounds, Assists, Steals, or Blocks in a single game."));

        // 3. Heating Up & Cooling Down (Last 5 Games PPG vs Season PPG)
        var seasonByPlayer = players.ToDictionary(p => p.PlayerId, p => p);
        var deltas = new List<(PlayerSeasonStatDto Player, double Last5Pts, double Delta)>();

        foreach (var (playerId, list) in logsByPlayer)
        {
            if (list.Count < 8 || !seasonByPlayer.TryGetValue(playerId, out var season) || season.MinutesPerGame < 18)
            {
                continue;
            }

            var last5 = list.TakeLast(5).Average(l => (double)l.Pts);
            deltas.Add((season, Math.Round(last5, 1), Math.Round(last5 - season.Pts, 1)));
        }

        var heatingUp = deltas
            .Where(x => x.Delta > 0)
            .OrderByDescending(x => x.Delta)
            .Take(maxRows)
            .Select(x => new FunStatRow(
                PlayerName: x.Player.PlayerName,
                TeamAbbreviation: x.Player.TeamAbbreviation,
                PrimaryMetric: $"+{x.Delta:0.0} PPG",
                StatLine: $"Last 5: {x.Last5Pts:0.0} PPG vs Season: {x.Player.Pts:0.0} PPG",
                Context: "Heating Up",
                IsFocusTeam: IsFocus(x.Player.TeamAbbreviation)))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "heating-up",
            Category: "Streaks & Trends",
            Title: "Heating Up (Last 5 vs. Season)",
            Subtitle: "Biggest positive scoring surges over a player's last 5 games (min 18 MPG).",
            BadgeText: "Hot",
            Rows: heatingUp,
            Explanation: "Compares a player's Points Per Game over their last 5 games against their full-season PPG average."));

        var coolingDown = deltas
            .Where(x => x.Delta < 0)
            .OrderBy(x => x.Delta)
            .Take(maxRows)
            .Select(x => new FunStatRow(
                PlayerName: x.Player.PlayerName,
                TeamAbbreviation: x.Player.TeamAbbreviation,
                PrimaryMetric: $"{x.Delta:0.0} PPG",
                StatLine: $"Last 5: {x.Last5Pts:0.0} PPG vs Season: {x.Player.Pts:0.0} PPG",
                Context: "Cooling Down",
                IsFocusTeam: IsFocus(x.Player.TeamAbbreviation)))
            .ToList();

        boards.Add(new FunStatBoard(
            Id: "cooling-down",
            Category: "Streaks & Trends",
            Title: "Cooling Down (Last 5 vs. Season)",
            Subtitle: "Steepest scoring dips over a player's last 5 games (min 18 MPG).",
            BadgeText: "Cold",
            Rows: coolingDown,
            Explanation: "Compares a player's Points Per Game over their last 5 games against their full-season PPG average to spot recent slumps."));

        return boards;
    }

    private static int LongestStreak(IReadOnlyList<PlayerGameLogDto> orderedLogs, Func<PlayerGameLogDto, bool> predicate)
    {
        var best = 0;
        var current = 0;
        foreach (var log in orderedLogs)
        {
            if (predicate(log))
            {
                current++;
                if (current > best) best = current;
            }
            else
            {
                current = 0;
            }
        }

        return best;
    }

    private static bool IsDoubleDouble(PlayerGameLogDto l)
    {
        var tens = 0;
        if (l.Pts >= 10) tens++;
        if (l.Reb >= 10) tens++;
        if (l.Ast >= 10) tens++;
        if (l.Stl >= 10) tens++;
        if (l.Blk >= 10) tens++;
        return tens >= 2;
    }

    private static int RankInPool(IReadOnlyList<PlayerSeasonStatDto> pool, int playerId, string statKey)
    {
        var ordered = pool
            .Select(p => (p.PlayerId, Val: p.GetNumericValue(statKey)))
            .Where(x => x.Val.HasValue)
            .OrderByDescending(x => x.Val!.Value)
            .ToList();

        return ordered.FindIndex(x => x.PlayerId == playerId) + 1;
    }

    private static string FormatPct(double? ratio) => ratio.HasValue ? $"{ratio.Value * 100.0:0.0}%" : "—";
    private static string FormatNum(double? val) => val.HasValue ? val.Value.ToString("0.0") : "—";
    private static string FormatSignedInt(int val) => val > 0 ? $"+{val}" : val.ToString();
    private static string FormatSignedNullable(double? val) => val.HasValue ? (val.Value > 0 ? $"+{val.Value:0.0}" : $"{val.Value:0.0}") : "—";
}
