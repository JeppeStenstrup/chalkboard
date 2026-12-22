namespace Chalkboard.Core.Nba;

public sealed record GamePbpInput(
    int ActionNumber,
    int Period,
    string Clock,
    string? TeamAbbreviation,
    string? PlayerName,
    string ActionType,
    string? SubType,
    string Description,
    int ScoreHome,
    int ScoreAway,
    bool IsFieldGoal,
    string? ShotResult,
    int? XLegacy,
    int? YLegacy,
    bool IsClutch,
    string? TaggedPlaySlug);

public sealed record PlayExecutionRow(
    string PlaySlug,
    string PlayName,
    string Category,
    int Made,
    int Attempts,
    double FgPct,
    int Points,
    int SampleActionNumber,
    string SampleTimestamp,
    string SampleDescription);

public sealed record PlayExecutionSummary(
    int TotalMade,
    int TotalAttempts,
    double TotalFgPct,
    IReadOnlyList<PlayExecutionRow> Plays);

public sealed record MiddleOutStatRow(
    string Key,
    string Label,
    double AwayValue,
    double HomeValue,
    string AwayDisplay,
    string HomeDisplay,
    double AwayBarPct,
    double HomeBarPct,
    bool LowerIsBetter = false)
{
    public bool AwayLeads => LowerIsBetter ? AwayValue < HomeValue : AwayValue > HomeValue;
    public bool HomeLeads => LowerIsBetter ? HomeValue < AwayValue : HomeValue > AwayValue;
}

public sealed record GameHighlightItem(
    string Badge,
    string Title,
    string Detail,
    int? ActionNumber = null,
    string? Timestamp = null);

public sealed record GameTopPerformer(
    string PlayerName,
    string TeamAbbreviation,
    int Pts,
    int Reb,
    int Ast,
    int Stl,
    int Blk,
    int Tov,
    int PlusMinus,
    double GameScore,
    double Minutes);

public sealed record GameBreakdownResult(
    PlayExecutionSummary AllPlays,
    PlayExecutionSummary AwayPlays,
    PlayExecutionSummary HomePlays,
    IReadOnlyList<MiddleOutStatRow> MiddleOutStats,
    IReadOnlyList<GameHighlightItem> Highlights,
    IReadOnlyList<GameTopPerformer> TopPerformers,
    int LeadChanges,
    int LargestAwayLead,
    int LargestHomeLead);

public static class GameBreakdownEngine
{
    public static GameBreakdownResult Analyze(
        string awayAbbr,
        string homeAbbr,
        int awayFinalScore,
        int homeFinalScore,
        IReadOnlyList<GamePbpInput> events,
        IReadOnlyList<PlayerGameLogDto> gameLogs,
        IReadOnlyDictionary<string, (string Name, string Category)> playCatalog)
    {
        var allPlays = BuildPlayExecutions(events, teamFilter: null, playCatalog);
        var awayPlays = BuildPlayExecutions(events, teamFilter: awayAbbr, playCatalog);
        var homePlays = BuildPlayExecutions(events, teamFilter: homeAbbr, playCatalog);

        var (leadChanges, largestAwayLead, largestHomeLead) = ComputeLeadMetrics(events);
        var middleOut = BuildMiddleOutStats(awayAbbr, homeAbbr, awayFinalScore, homeFinalScore, events, gameLogs);
        var topPerformers = BuildTopPerformers(gameLogs);
        var highlights = BuildHighlights(
            awayAbbr,
            homeAbbr,
            events,
            allPlays,
            topPerformers,
            leadChanges,
            largestAwayLead,
            largestHomeLead);

        return new GameBreakdownResult(
            AllPlays: allPlays,
            AwayPlays: awayPlays,
            HomePlays: homePlays,
            MiddleOutStats: middleOut,
            Highlights: highlights,
            TopPerformers: topPerformers,
            LeadChanges: leadChanges,
            LargestAwayLead: largestAwayLead,
            LargestHomeLead: largestHomeLead);
    }

    private static PlayExecutionSummary BuildPlayExecutions(
        IReadOnlyList<GamePbpInput> events,
        string? teamFilter,
        IReadOnlyDictionary<string, (string Name, string Category)> playCatalog)
    {
        var buckets = new Dictionary<string, (int Made, int Attempts, int Points, GamePbpInput Sample)>(StringComparer.OrdinalIgnoreCase);

        foreach (var ev in events)
        {
            var isFg = ev.IsFieldGoal
                || string.Equals(ev.ActionType, "2pt", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ev.ActionType, "3pt", StringComparison.OrdinalIgnoreCase);
            if (!isFg)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(teamFilter)
                && !string.Equals(ev.TeamAbbreviation, teamFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var slug = !string.IsNullOrWhiteSpace(ev.TaggedPlaySlug)
                ? ev.TaggedPlaySlug
                : PlayByPlayPlayMatcher.MatchEvent(ev.ActionType, ev.SubType, ev.Description, ev.XLegacy, ev.YLegacy)?.PlaySlug;

            if (string.IsNullOrWhiteSpace(slug))
            {
                continue;
            }

            var isMade = string.Equals(ev.ShotResult, "Made", StringComparison.OrdinalIgnoreCase);
            var isThree = string.Equals(ev.ActionType, "3pt", StringComparison.OrdinalIgnoreCase)
                || ev.Description.Contains("3PT", StringComparison.OrdinalIgnoreCase);
            var pts = isMade ? (isThree ? 3 : 2) : 0;

            if (buckets.TryGetValue(slug, out var cur))
            {
                // Prefer a made shot as the representative sample event if we didn't have one yet.
                var sample = !string.Equals(cur.Sample.ShotResult, "Made", StringComparison.OrdinalIgnoreCase) && isMade
                    ? ev
                    : cur.Sample;
                buckets[slug] = (cur.Made + (isMade ? 1 : 0), cur.Attempts + 1, cur.Points + pts, sample);
            }
            else
            {
                buckets[slug] = (isMade ? 1 : 0, 1, pts, ev);
            }
        }

        var rows = buckets
            .Select(kvp =>
            {
                var (made, attempts, pts, sample) = kvp.Value;
                var info = playCatalog.TryGetValue(kvp.Key, out var meta)
                    ? meta
                    : (Name: kvp.Key, Category: "Playbook");
                var fgPct = attempts > 0 ? Math.Round(made * 100.0 / attempts, 1) : 0.0;
                return new PlayExecutionRow(
                    PlaySlug: kvp.Key,
                    PlayName: info.Name,
                    Category: info.Category,
                    Made: made,
                    Attempts: attempts,
                    FgPct: fgPct,
                    Points: pts,
                    SampleActionNumber: sample.ActionNumber,
                    SampleTimestamp: PlayByPlayPlayMatcher.FormatInGameTimestamp(sample.Period, sample.Clock),
                    SampleDescription: sample.Description);
            })
            .OrderByDescending(r => r.Attempts)
            .ThenByDescending(r => r.FgPct)
            .ToList();

        var totalMade = rows.Sum(r => r.Made);
        var totalAttempts = rows.Sum(r => r.Attempts);
        var totalPct = totalAttempts > 0 ? Math.Round(totalMade * 100.0 / totalAttempts, 1) : 0.0;

        return new PlayExecutionSummary(totalMade, totalAttempts, totalPct, rows);
    }

    private static IReadOnlyList<MiddleOutStatRow> BuildMiddleOutStats(
        string awayAbbr,
        string homeAbbr,
        int awayFinalScore,
        int homeFinalScore,
        IReadOnlyList<GamePbpInput> events,
        IReadOnlyList<PlayerGameLogDto> gameLogs)
    {
        var awayLogs = gameLogs.Where(l => string.Equals(l.TeamAbbreviation, awayAbbr, StringComparison.OrdinalIgnoreCase)).ToList();
        var homeLogs = gameLogs.Where(l => string.Equals(l.TeamAbbreviation, homeAbbr, StringComparison.OrdinalIgnoreCase)).ToList();

        var rows = new List<MiddleOutStatRow>();

        if (awayLogs.Count > 0 && homeLogs.Count > 0)
        {
            var awayPts = awayLogs.Sum(l => l.Pts);
            var homePts = homeLogs.Sum(l => l.Pts);
            rows.Add(MakeRow("PTS", "PTS", awayPts, homePts, awayPts.ToString(), homePts.ToString()));

            var awayFgm = awayLogs.Sum(l => l.Fgm);
            var awayFga = awayLogs.Sum(l => l.Fga);
            var homeFgm = homeLogs.Sum(l => l.Fgm);
            var homeFga = homeLogs.Sum(l => l.Fga);
            var awayFgPct = awayFga > 0 ? Math.Round(awayFgm * 100.0 / awayFga, 1) : 0;
            var homeFgPct = homeFga > 0 ? Math.Round(homeFgm * 100.0 / homeFga, 1) : 0;
            rows.Add(MakeRow("FG%", "FG%", awayFgPct, homeFgPct, $"{awayFgPct:0.0}% ({awayFgm}/{awayFga})", $"{homeFgPct:0.0}% ({homeFgm}/{homeFga})"));

            var away3m = awayLogs.Sum(l => l.Fg3m);
            var away3a = awayLogs.Sum(l => l.Fg3a);
            var home3m = homeLogs.Sum(l => l.Fg3m);
            var home3a = homeLogs.Sum(l => l.Fg3a);
            var away3Pct = away3a > 0 ? Math.Round(away3m * 100.0 / away3a, 1) : 0;
            var home3Pct = home3a > 0 ? Math.Round(home3m * 100.0 / home3a, 1) : 0;
            rows.Add(MakeRow("3P%", "3P%", away3Pct, home3Pct, $"{away3Pct:0.0}% ({away3m}/{away3a})", $"{home3Pct:0.0}% ({home3m}/{home3a})"));

            var awayFtm = awayLogs.Sum(l => l.Ftm);
            var awayFta = awayLogs.Sum(l => l.Fta);
            var homeFtm = homeLogs.Sum(l => l.Ftm);
            var homeFta = homeLogs.Sum(l => l.Fta);
            var awayFtPct = awayFta > 0 ? Math.Round(awayFtm * 100.0 / awayFta, 1) : 0;
            var homeFtPct = homeFta > 0 ? Math.Round(homeFtm * 100.0 / homeFta, 1) : 0;
            rows.Add(MakeRow("FT%", "FT%", awayFtPct, homeFtPct, $"{awayFtPct:0.0}% ({awayFtm}/{awayFta})", $"{homeFtPct:0.0}% ({homeFtm}/{homeFta})"));

            var awayReb = awayLogs.Sum(l => l.Reb);
            var homeReb = homeLogs.Sum(l => l.Reb);
            rows.Add(MakeRow("REB", "REB", awayReb, homeReb, awayReb.ToString(), homeReb.ToString()));

            var awayAst = awayLogs.Sum(l => l.Ast);
            var homeAst = homeLogs.Sum(l => l.Ast);
            rows.Add(MakeRow("AST", "AST", awayAst, homeAst, awayAst.ToString(), homeAst.ToString()));

            var awayStl = awayLogs.Sum(l => l.Stl);
            var homeStl = homeLogs.Sum(l => l.Stl);
            rows.Add(MakeRow("STL", "STL", awayStl, homeStl, awayStl.ToString(), homeStl.ToString()));

            var awayBlk = awayLogs.Sum(l => l.Blk);
            var homeBlk = homeLogs.Sum(l => l.Blk);
            rows.Add(MakeRow("BLK", "BLK", awayBlk, homeBlk, awayBlk.ToString(), homeBlk.ToString()));

            var awayTov = awayLogs.Sum(l => l.Tov);
            var homeTov = homeLogs.Sum(l => l.Tov);
            rows.Add(MakeRow("TOV", "TOV", awayTov, homeTov, awayTov.ToString(), homeTov.ToString(), lowerIsBetter: true));
        }
        else
        {
            // Fallback derived directly from PBP events when player box scores aren't present for this game.
            rows.Add(MakeRow("PTS", "PTS", awayFinalScore, homeFinalScore, awayFinalScore.ToString(), homeFinalScore.ToString()));

            var (awayFgm, awayFga) = CountPbpShots(events, awayAbbr, threeOnly: false);
            var (homeFgm, homeFga) = CountPbpShots(events, homeAbbr, threeOnly: false);
            var awayFgPct = awayFga > 0 ? Math.Round(awayFgm * 100.0 / awayFga, 1) : 0;
            var homeFgPct = homeFga > 0 ? Math.Round(homeFgm * 100.0 / homeFga, 1) : 0;
            rows.Add(MakeRow("FG%", "FG%", awayFgPct, homeFgPct, $"{awayFgPct:0.0}% ({awayFgm}/{awayFga})", $"{homeFgPct:0.0}% ({homeFgm}/{homeFga})"));

            var (away3m, away3a) = CountPbpShots(events, awayAbbr, threeOnly: true);
            var (home3m, home3a) = CountPbpShots(events, homeAbbr, threeOnly: true);
            var away3Pct = away3a > 0 ? Math.Round(away3m * 100.0 / away3a, 1) : 0;
            var home3Pct = home3a > 0 ? Math.Round(home3m * 100.0 / home3a, 1) : 0;
            rows.Add(MakeRow("3P%", "3P%", away3Pct, home3Pct, $"{away3Pct:0.0}% ({away3m}/{away3a})", $"{home3Pct:0.0}% ({home3m}/{home3a})"));

            var awayReb = events.Count(e => string.Equals(e.TeamAbbreviation, awayAbbr, StringComparison.OrdinalIgnoreCase) && e.ActionType.Equals("rebound", StringComparison.OrdinalIgnoreCase));
            var homeReb = events.Count(e => string.Equals(e.TeamAbbreviation, homeAbbr, StringComparison.OrdinalIgnoreCase) && e.ActionType.Equals("rebound", StringComparison.OrdinalIgnoreCase));
            rows.Add(MakeRow("REB", "REB", awayReb, homeReb, awayReb.ToString(), homeReb.ToString()));

            var awayTov = events.Count(e => string.Equals(e.TeamAbbreviation, awayAbbr, StringComparison.OrdinalIgnoreCase) && e.ActionType.Equals("turnover", StringComparison.OrdinalIgnoreCase));
            var homeTov = events.Count(e => string.Equals(e.TeamAbbreviation, homeAbbr, StringComparison.OrdinalIgnoreCase) && e.ActionType.Equals("turnover", StringComparison.OrdinalIgnoreCase));
            rows.Add(MakeRow("TOV", "TOV", awayTov, homeTov, awayTov.ToString(), homeTov.ToString(), lowerIsBetter: true));
        }

        // Always add PBP-derived Clutch PTS if clutch events occurred
        var awayClutchPts = CountClutchPoints(events, awayAbbr);
        var homeClutchPts = CountClutchPoints(events, homeAbbr);
        if (awayClutchPts > 0 || homeClutchPts > 0)
        {
            rows.Add(MakeRow("Clutch PTS", "Clutch PTS", awayClutchPts, homeClutchPts, awayClutchPts.ToString(), homeClutchPts.ToString()));
        }

        return rows;
    }

    private static MiddleOutStatRow MakeRow(
        string key,
        string label,
        double awayVal,
        double homeVal,
        string awayDisplay,
        string homeDisplay,
        bool lowerIsBetter = false)
    {
        var max = Math.Max(awayVal, homeVal);
        var awayPct = max > 0 ? Math.Round(Math.Clamp(awayVal / max * 100.0, awayVal > 0 ? 6 : 0, 100), 1) : 0;
        var homePct = max > 0 ? Math.Round(Math.Clamp(homeVal / max * 100.0, homeVal > 0 ? 6 : 0, 100), 1) : 0;
        return new MiddleOutStatRow(key, label, awayVal, homeVal, awayDisplay, homeDisplay, awayPct, homePct, lowerIsBetter);
    }

    private static (int Made, int Attempts) CountPbpShots(IReadOnlyList<GamePbpInput> events, string teamAbbr, bool threeOnly)
    {
        var made = 0;
        var attempts = 0;
        foreach (var e in events)
        {
            if (!string.Equals(e.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase)) continue;
            var is3 = string.Equals(e.ActionType, "3pt", StringComparison.OrdinalIgnoreCase);
            var is2 = string.Equals(e.ActionType, "2pt", StringComparison.OrdinalIgnoreCase);
            if (threeOnly ? !is3 : !(is2 || is3)) continue;
            attempts++;
            if (string.Equals(e.ShotResult, "Made", StringComparison.OrdinalIgnoreCase)) made++;
        }

        return (made, attempts);
    }

    private static int CountClutchPoints(IReadOnlyList<GamePbpInput> events, string teamAbbr)
    {
        var pts = 0;
        foreach (var e in events)
        {
            if (!e.IsClutch || !string.Equals(e.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.Equals(e.ShotResult, "Made", StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(e.ActionType, "3pt", StringComparison.OrdinalIgnoreCase)) pts += 3;
            else if (string.Equals(e.ActionType, "2pt", StringComparison.OrdinalIgnoreCase)) pts += 2;
            else if (string.Equals(e.ActionType, "freethrow", StringComparison.OrdinalIgnoreCase)) pts += 1;
        }

        return pts;
    }

    private static (int LeadChanges, int LargestAwayLead, int LargestHomeLead) ComputeLeadMetrics(IReadOnlyList<GamePbpInput> events)
    {
        var leadChanges = 0;
        var largestAway = 0;
        var largestHome = 0;
        var lastLeader = 0; // -1 = away, 1 = home

        foreach (var ev in events)
        {
            var diff = ev.ScoreHome - ev.ScoreAway;
            if (diff > largestHome) largestHome = diff;
            if (-diff > largestAway) largestAway = -diff;

            var leader = diff > 0 ? 1 : diff < 0 ? -1 : 0;
            if (leader != 0)
            {
                if (lastLeader != 0 && leader != lastLeader)
                {
                    leadChanges++;
                }

                lastLeader = leader;
            }
        }

        return (leadChanges, largestAway, largestHome);
    }

    private static IReadOnlyList<GameTopPerformer> BuildTopPerformers(IReadOnlyList<PlayerGameLogDto> gameLogs) =>
        gameLogs
            .OrderByDescending(l => l.GameScore)
            .ThenByDescending(l => l.Pts)
            .Take(6)
            .Select(l => new GameTopPerformer(
                PlayerName: l.PlayerName,
                TeamAbbreviation: l.TeamAbbreviation,
                Pts: l.Pts,
                Reb: l.Reb,
                Ast: l.Ast,
                Stl: l.Stl,
                Blk: l.Blk,
                Tov: l.Tov,
                PlusMinus: l.PlusMinus,
                GameScore: l.GameScore,
                Minutes: l.Minutes))
            .ToList();

    private static IReadOnlyList<GameHighlightItem> BuildHighlights(
        string awayAbbr,
        string homeAbbr,
        IReadOnlyList<GamePbpInput> events,
        PlayExecutionSummary allPlays,
        IReadOnlyList<GameTopPerformer> topPerformers,
        int leadChanges,
        int largestAwayLead,
        int largestHomeLead)
    {
        var highlights = new List<GameHighlightItem>();

        if (topPerformers.Count > 0)
        {
            var mvp = topPerformers[0];
            highlights.Add(new GameHighlightItem(
                Badge: "Game MVP",
                Title: $"{mvp.PlayerName} ({mvp.TeamAbbreviation}) — {mvp.Pts} PTS, {mvp.Reb} REB, {mvp.Ast} AST",
                Detail: $"Led the game with a {mvp.GameScore:0.0} GmSc in {mvp.Minutes:0}m ({(mvp.PlusMinus >= 0 ? "+" : "")}{mvp.PlusMinus} +/-)."));
        }

        if (events.Count > 0)
        {
            highlights.Add(new GameHighlightItem(
                Badge: "Game Flow",
                Title: $"{leadChanges} Lead Change{(leadChanges == 1 ? "" : "s")}",
                Detail: $"Largest leads: {awayAbbr} by {largestAwayLead}, {homeAbbr} by {largestHomeLead}."));
        }

        // Detect biggest scoring run from PBP
        var scoringPoints = events
            .Select(e => new ScoringEventPoint(e.ActionNumber, e.Period, e.ScoreHome, e.ScoreAway, e.TeamAbbreviation))
            .ToList();
        var runMap = ScoringRunDetector.DetectRuns(scoringPoints, homeAbbr, awayAbbr);
        if (runMap.Count > 0)
        {
            var firstRunAction = runMap.Keys.Min();
            var runLabel = runMap[firstRunAction];
            var runEv = events.FirstOrDefault(e => e.ActionNumber == firstRunAction);
            highlights.Add(new GameHighlightItem(
                Badge: "Momentum",
                Title: $"Key Scoring Run: {runLabel}",
                Detail: runEv?.Description ?? "Sustained scoring burst shifted game control.",
                ActionNumber: firstRunAction,
                Timestamp: runEv is not null ? PlayByPlayPlayMatcher.FormatInGameTimestamp(runEv.Period, runEv.Clock) : null));
        }

        // Best & Coldest executed play (min 3 attempts)
        var qualifiedPlays = allPlays.Plays.Where(p => p.Attempts >= 3).ToList();
        if (qualifiedPlays.Count > 0)
        {
            var best = qualifiedPlays.OrderByDescending(p => p.FgPct).ThenByDescending(p => p.Made).First();
            highlights.Add(new GameHighlightItem(
                Badge: "Best Executed",
                Title: $"{best.PlayName}: {best.Made}/{best.Attempts} ({best.FgPct:0.0}% FG)",
                Detail: $"Generated {best.Points} PTS — e.g. {best.SampleDescription}",
                ActionNumber: best.SampleActionNumber,
                Timestamp: best.SampleTimestamp));

            var coldest = qualifiedPlays.OrderBy(p => p.FgPct).ThenByDescending(p => p.Attempts).First();
            if (!string.Equals(coldest.PlaySlug, best.PlaySlug, StringComparison.OrdinalIgnoreCase))
            {
                highlights.Add(new GameHighlightItem(
                    Badge: "Toughest Look",
                    Title: $"{coldest.PlayName}: {coldest.Made}/{coldest.Attempts} ({coldest.FgPct:0.0}% FG)",
                    Detail: $"Coldest high-volume action ({coldest.Attempts} attempts).",
                    ActionNumber: coldest.SampleActionNumber,
                    Timestamp: coldest.SampleTimestamp));
            }
        }

        // Clutch moment
        var clutchEvents = events.Where(e => e.IsClutch).ToList();
        if (clutchEvents.Count > 0)
        {
            var clutchMade = clutchEvents.LastOrDefault(e => string.Equals(e.ShotResult, "Made", StringComparison.OrdinalIgnoreCase))
                ?? clutchEvents[0];
            highlights.Add(new GameHighlightItem(
                Badge: "Clutch Time",
                Title: $"{clutchEvents.Count} Clutch Events in Final 5 Minutes",
                Detail: clutchMade.Description,
                ActionNumber: clutchMade.ActionNumber,
                Timestamp: PlayByPlayPlayMatcher.FormatInGameTimestamp(clutchMade.Period, clutchMade.Clock)));
        }

        return highlights;
    }
}
