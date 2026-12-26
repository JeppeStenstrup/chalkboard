using Chalkboard.Core.Court;

namespace Chalkboard.Core.Nhl;

public static class NhlGameDnaEngine
{
    public static double EstimateShotXg(int xCoord, int yCoord, string? shotType, string? situationCode, string eventType)
    {
        if (eventType == "blocked-shot")
            return 0.015;

        var zone = NhlRinkGeometry.ClassifyDangerZone(xCoord, yCoord);
        var baseXg = zone switch
        {
            "High-Danger Crease" => 0.24,
            "Slot" => 0.115,
            "Perimeter / Wings" => 0.048,
            "Point / Blue Line" => 0.028,
            _ => 0.014
        };

        var typeMult = (shotType ?? "").ToLowerInvariant() switch
        {
            "tip-in" or "deflected" => 1.35,
            "wrap-around" => 1.25,
            "backhand" => 1.08,
            "snap" => 1.04,
            "slap" => 0.85,
            _ => 1.0
        };

        var strengthMult = 1.0;
        if (!string.IsNullOrWhiteSpace(situationCode) && situationCode.Length == 4)
        {
            var awaySkaters = situationCode[1] - '0';
            var homeSkaters = situationCode[2] - '0';
            var emptyNet = situationCode[0] == '0' || situationCode[3] == '0';
            if (emptyNet) strengthMult = 2.4;
            else if (awaySkaters != homeSkaters) strengthMult = 1.22;
        }

        var missPenalty = eventType == "missed-shot" ? 0.65 : 1.0;
        return Math.Clamp(baseXg * typeMult * strengthMult * missPenalty, 0.008, 0.65);
    }

    public static NhlGameDnaDto Build(
        string gameId,
        string awayTeam,
        string homeTeam,
        int awayScore,
        int homeScore,
        IReadOnlyList<NhlPbpInput> events,
        IReadOnlyList<NhlShotInput> shots,
        IReadOnlyList<NhlShiftInput> shifts)
    {
        var maxPeriod = Math.Max(3, events.Count > 0 ? events.Max(e => e.Period) : 3);
        var totalSec = maxPeriod <= 3 ? 3600.0 : 3600.0 + (maxPeriod - 3) * 300.0;

        var scoreFlow = BuildScoreFlow(awayTeam, homeTeam, awayScore, homeScore, events, maxPeriod, totalSec);
        var shiftGantt = BuildShiftGantt(awayTeam, homeTeam, events, shifts, maxPeriod, totalSec);
        var processLuck = BuildProcessLuck(awayTeam, homeTeam, awayScore, homeScore, shots);
        var assistWeb = BuildAssistWeb(awayTeam, homeTeam, events);
        var fourPillars = BuildFourPillars(awayTeam, homeTeam, awayScore, homeScore, events, shots, processLuck);
        var middleOut = BuildMiddleOut(awayTeam, homeTeam, awayScore, homeScore, events, shots, processLuck, fourPillars);
        var (leadChanges, maxAwayLead, maxHomeLead) = ComputeLeadStats(scoreFlow.Points);
        var highlights = BuildHighlights(awayTeam, homeTeam, awayScore, homeScore, events, processLuck, scoreFlow, leadChanges);

        return new NhlGameDnaDto(
            GameId: gameId,
            AwayTeam: awayTeam,
            HomeTeam: homeTeam,
            AwayScore: awayScore,
            HomeScore: homeScore,
            ScoreFlow: scoreFlow,
            ShiftGantt: shiftGantt,
            ProcessLuck: processLuck,
            AssistWeb: assistWeb,
            FourPillars: fourPillars,
            MiddleOutStats: middleOut,
            Highlights: highlights,
            LeadChanges: leadChanges,
            LargestAwayLead: maxAwayLead,
            LargestHomeLead: maxHomeLead);
    }

    public static double ToElapsedSeconds(int period, string? timeInPeriod)
    {
        var periodStart = period <= 3 ? (period - 1) * 1200.0 : 3600.0 + (period - 4) * 300.0;
        var inPeriod = 0.0;
        if (!string.IsNullOrWhiteSpace(timeInPeriod) && timeInPeriod.Contains(':'))
        {
            var parts = timeInPeriod.Split(':');
            if (int.TryParse(parts[0], out var m) && int.TryParse(parts[1], out var s))
                inPeriod = m * 60.0 + s;
        }
        return periodStart + Math.Max(0.0, inPeriod);
    }

    private static NhlScoreFlowRiverDto BuildScoreFlow(
        string awayTeam,
        string homeTeam,
        int awayScore,
        int homeScore,
        IReadOnlyList<NhlPbpInput> events,
        int maxPeriod,
        double totalSec)
    {
        var points = new List<NhlScoreFlowPointDto>
        {
            new(0, 1, "00:00", 0, 0, 0, false)
        };
        var pins = new List<NhlScoreFlowPinDto>();
        var runs = new List<NhlGoalRunDto>();

        string? runTeam = null;
        double runStart = 0;
        int runCount = 0;
        double lastElapsed = 0;

        foreach (var ev in events.OrderBy(e => e.Period).ThenBy(e => e.EventId))
        {
            var elapsed = Math.Clamp(ToElapsedSeconds(ev.Period, ev.TimeInPeriod), 0, totalSec);
            lastElapsed = elapsed;
            var margin = ev.ScoreHome - ev.ScoreAway;
            var isClutch = ev.Period >= 3 && Math.Abs(margin) <= 1;

            if (ev.EventType == "goal")
            {
                points.Add(new NhlScoreFlowPointDto(elapsed, ev.Period, ev.TimeInPeriod, ev.ScoreHome, ev.ScoreAway, margin, isClutch));
                var isHome = string.Equals(ev.TeamAbbreviation, homeTeam, StringComparison.OrdinalIgnoreCase);
                var strength = NhlSituationFormatter.FormatStrength(ev.SituationCode);
                var isPp = strength != "5v5" && !strength.Contains("EN");
                var isEn = strength.Contains("EN");

                if (isPp || isEn)
                {
                    pins.Add(new NhlScoreFlowPinDto(
                        elapsed, ev.Period, ev.TimeInPeriod, ev.TeamAbbreviation, isHome,
                        isEn ? "EN" : "PP",
                        $"{ev.TeamAbbreviation} {(isEn ? "EN" : "PP")} Goal: {ev.PlayerName}"));
                }

                if (string.Equals(runTeam, ev.TeamAbbreviation, StringComparison.OrdinalIgnoreCase))
                {
                    runCount++;
                }
                else
                {
                    if (runTeam is not null && runCount >= 2)
                    {
                        runs.Add(new NhlGoalRunDto(runTeam, string.Equals(runTeam, homeTeam, StringComparison.OrdinalIgnoreCase),
                            runStart, elapsed, runCount, $"{runTeam} {runCount}-goal run"));
                    }
                    runTeam = ev.TeamAbbreviation;
                    runStart = elapsed;
                    runCount = 1;
                }
            }
            else if (ev.EventType == "penalty" && pins.Count < 18)
            {
                var isHome = string.Equals(ev.TeamAbbreviation, homeTeam, StringComparison.OrdinalIgnoreCase);
                pins.Add(new NhlScoreFlowPinDto(
                    elapsed, ev.Period, ev.TimeInPeriod, ev.TeamAbbreviation, isHome,
                    "PEN", ev.Description));
            }
        }

        if (runTeam is not null && runCount >= 2)
        {
            runs.Add(new NhlGoalRunDto(runTeam, string.Equals(runTeam, homeTeam, StringComparison.OrdinalIgnoreCase),
                runStart, Math.Max(lastElapsed, totalSec), runCount, $"{runTeam} {runCount}-goal run"));
        }

        points.Add(new NhlScoreFlowPointDto(totalSec, maxPeriod, "END", homeScore, awayScore, homeScore - awayScore, false));
        var maxAbsMargin = Math.Max(2, points.Max(p => Math.Abs(p.HomeMargin)));

        double? clutchStart = points.FirstOrDefault(p => p.IsClutch)?.ElapsedSeconds;
        double? clutchEnd = clutchStart.HasValue ? points.LastOrDefault(p => p.IsClutch)?.ElapsedSeconds ?? totalSec : null;

        return new NhlScoreFlowRiverDto(totalSec, maxPeriod, maxAbsMargin, points, runs, pins, clutchStart, clutchEnd);
    }

    private static NhlShiftGanttDto BuildShiftGantt(
        string awayTeam,
        string homeTeam,
        IReadOnlyList<NhlPbpInput> events,
        IReadOnlyList<NhlShiftInput> shifts,
        int maxPeriod,
        double totalSec)
    {
        var eventsByPlayer = events
            .Where(e => e.PlayerId.HasValue && e.EventType is "goal" or "penalty")
            .GroupBy(e => e.PlayerId!.Value)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e => new NhlShiftEventPinDto(
                    ToElapsedSeconds(e.Period, e.TimeInPeriod),
                    e.Period,
                    e.EventType,
                    e.Description)).ToList());

        List<NhlPlayerShiftRowDto> BuildTeamRows(string teamAbbr) =>
            shifts
                .Where(s => string.Equals(s.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase))
                .GroupBy(s => (s.PlayerId, s.PlayerName))
                .Select(g =>
                {
                    var isGoalie = g.Any(x => x.IsGoalie || x.DurationSeconds >= 300);
                    var totalToi = g.Sum(x => x.DurationSeconds);
                    var count = g.Count();
                    var spans = g.OrderBy(x => x.Period).ThenBy(x => x.StartSeconds)
                        .Select(x =>
                        {
                            var pBase = x.Period <= 3 ? (x.Period - 1) * 1200.0 : 3600.0 + (x.Period - 4) * 300.0;
                            return new NhlPlayerShiftSpanDto(
                                pBase + x.StartSeconds,
                                pBase + x.EndSeconds,
                                x.Period,
                                x.DurationSeconds,
                                $"{x.StartSeconds / 60}:{x.StartSeconds % 60:00}",
                                $"{x.EndSeconds / 60}:{x.EndSeconds % 60:00}");
                        }).ToList();

                    return new NhlPlayerShiftRowDto(
                        g.Key.PlayerId,
                        g.Key.PlayerName,
                        teamAbbr,
                        isGoalie,
                        Math.Round(totalToi / 60.0, 1),
                        count,
                        count > 0 ? Math.Round((double)totalToi / count, 0) : 0,
                        spans,
                        eventsByPlayer.GetValueOrDefault(g.Key.PlayerId) ?? []);
                })
                .OrderByDescending(r => r.IsGoalie)
                .ThenByDescending(r => r.TotalToiMinutes)
                .Take(16)
                .ToList();

        return new NhlShiftGanttDto(totalSec, maxPeriod, BuildTeamRows(awayTeam), BuildTeamRows(homeTeam));
    }

    private static NhlProcessLuckSummaryDto BuildProcessLuck(
        string awayTeam,
        string homeTeam,
        int awayScore,
        int homeScore,
        IReadOnlyList<NhlShotInput> shots)
    {
        NhlTeamProcessLuckDto BuildTeam(string teamAbbr, int goalsFor, int goalsAgainst, IEnumerable<NhlShotInput> oppShots)
        {
            var teamShots = shots.Where(s => string.Equals(s.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase)).ToList();
            var sog = teamShots.Count(s => s.EventType is "goal" or "shot-on-goal");
            var xg = Math.Round(teamShots.Sum(s => EstimateShotXg(s.XCoord, s.YCoord, s.ShotType, s.SituationCode, s.EventType)), 2);
            var oppXg = Math.Round(oppShots.Sum(s => EstimateShotXg(s.XCoord, s.YCoord, s.ShotType, s.SituationCode, s.EventType)), 2);

            var actualSh = sog > 0 ? Math.Round((double)goalsFor / sog * 100.0, 1) : 0.0;
            var expectedSh = sog > 0 ? Math.Round(xg / sog * 100.0, 1) : 0.0;

            var zoneSplits = teamShots
                .GroupBy(s => NhlRinkGeometry.ClassifyDangerZone(s.XCoord, s.YCoord))
                .Select(g =>
                {
                    var zSog = g.Count(x => x.EventType is "goal" or "shot-on-goal");
                    var zGoals = g.Count(x => x.IsGoal);
                    var zXg = Math.Round(g.Sum(x => EstimateShotXg(x.XCoord, x.YCoord, x.ShotType, x.SituationCode, x.EventType)), 2);
                    return new NhlZoneXgSplitDto(g.Key, zSog, zGoals, zXg, Math.Round(zGoals - zXg, 2));
                })
                .OrderByDescending(z => z.ExpectedGoals)
                .ToList();

            return new NhlTeamProcessLuckDto(
                teamAbbr, sog, teamShots.Count, goalsFor, xg,
                Math.Round(goalsFor - xg, 2), actualSh, expectedSh,
                Math.Round(oppXg - goalsAgainst, 2), zoneSplits);
        }

        var awayShotsList = shots.Where(s => string.Equals(s.TeamAbbreviation, awayTeam, StringComparison.OrdinalIgnoreCase)).ToList();
        var homeShotsList = shots.Where(s => string.Equals(s.TeamAbbreviation, homeTeam, StringComparison.OrdinalIgnoreCase)).ToList();

        var awayDto = BuildTeam(awayTeam, awayScore, homeScore, homeShotsList);
        var homeDto = BuildTeam(homeTeam, homeScore, awayScore, awayShotsList);

        var winner = homeScore > awayScore ? homeDto : awayDto;
        var loser = homeScore > awayScore ? awayDto : homeDto;

        string badge;
        string detail;
        if (winner.ExpectedGoals < loser.ExpectedGoals - 0.5 && winner.GoalieGsax >= 1.0)
        {
            badge = "Goalie Robbery";
            detail = $"{winner.TeamAbbreviation} won despite trailing in xG ({winner.ExpectedGoals:0.00} vs {loser.ExpectedGoals:0.00}), backed by +{winner.GoalieGsax:0.00} GSAx in net.";
        }
        else if (winner.FinishingDelta >= 1.2)
        {
            badge = "Clinical Finishing";
            detail = $"{winner.TeamAbbreviation} buried {winner.Goals} goals on {winner.ExpectedGoals:0.00} xG (+{winner.FinishingDelta:0.00} above expected).";
        }
        else
        {
            badge = "Process Held";
            detail = $"Shot quality tracked the result: {awayTeam} {awayDto.ExpectedGoals:0.00} xG vs {homeTeam} {homeDto.ExpectedGoals:0.00} xG.";
        }

        return new NhlProcessLuckSummaryDto(awayDto, homeDto, badge, detail);
    }

    private static NhlFourPillarsSummaryDto BuildFourPillars(
        string awayTeam,
        string homeTeam,
        int awayScore,
        int homeScore,
        IReadOnlyList<NhlPbpInput> events,
        IReadOnlyList<NhlShotInput> shots,
        NhlProcessLuckSummaryDto process)
    {
        var totalSog = Math.Max(1, process.Away.ShotsOnGoal + process.Home.ShotsOnGoal);

        NhlTeamFourPillarsDto BuildTeam(string team, int gf, int ga, NhlTeamProcessLuckDto p, int oppSog)
        {
            var teamShots = shots.Where(s => string.Equals(s.TeamAbbreviation, team, StringComparison.OrdinalIgnoreCase)).ToList();
            var slotCount = teamShots.Count(s => NhlRinkGeometry.ClassifyDangerZone(s.XCoord, s.YCoord) is "High-Danger Crease" or "Slot");
            var slotPct = teamShots.Count > 0 ? Math.Round((double)slotCount / teamShots.Count * 100.0, 1) : 0.0;

            var svPct = oppSog > 0 ? Math.Round((double)(oppSog - ga) / oppSog * 100.0, 1) : 100.0;
            var pdo = Math.Round(p.ActualShPct + svPct, 1);
            var shotShare = Math.Round((double)p.ShotsOnGoal / totalSog * 100.0, 1);

            var ppGoals = events.Count(e => e.EventType == "goal"
                                            && string.Equals(e.TeamAbbreviation, team, StringComparison.OrdinalIgnoreCase)
                                            && NhlSituationFormatter.FormatStrength(e.SituationCode) is var st && st != "5v5" && !st.Contains("EN"));
            var penalties = events.Count(e => e.EventType == "penalty" && string.Equals(e.TeamAbbreviation, team, StringComparison.OrdinalIgnoreCase));
            var foWins = events.Count(e => e.EventType == "faceoff" && string.Equals(e.TeamAbbreviation, team, StringComparison.OrdinalIgnoreCase));
            var totalFo = events.Count(e => e.EventType == "faceoff");
            var foPct = totalFo > 0 ? Math.Round((double)foWins / totalFo * 100.0, 1) : 50.0;
            var hits = events.Count(e => e.EventType == "hit" && string.Equals(e.TeamAbbreviation, team, StringComparison.OrdinalIgnoreCase));
            var blocks = events.Count(e => e.EventType == "blocked-shot" && !string.Equals(e.TeamAbbreviation, team, StringComparison.OrdinalIgnoreCase));

            return new NhlTeamFourPillarsDto(team, p.ActualShPct, svPct, pdo, shotShare, slotPct, ppGoals, penalties, foPct, hits, blocks);
        }

        var awayP = BuildTeam(awayTeam, awayScore, homeScore, process.Away, process.Home.ShotsOnGoal);
        var homeP = BuildTeam(homeTeam, homeScore, awayScore, process.Home, process.Away.ShotsOnGoal);

        var pdoEdge = homeP.Pdo >= awayP.Pdo
            ? $"{homeTeam} PDO {homeP.Pdo:0.0} vs {awayTeam} {awayP.Pdo:0.0}"
            : $"{awayTeam} PDO {awayP.Pdo:0.0} vs {homeTeam} {homeP.Pdo:0.0}";

        return new NhlFourPillarsSummaryDto(awayP, homeP, pdoEdge);
    }

    public static NhlAssistWebDto BuildAssistWeb(
        string awayTeam,
        string homeTeam,
        IReadOnlyList<NhlPbpInput> events)
    {
        var goals = events.Where(e => e.EventType == "goal" && !string.IsNullOrWhiteSpace(e.TeamAbbreviation)).ToList();
        var goalPoints = goals
            .Where(g => g.XCoord.HasValue && g.YCoord.HasValue)
            .Select(g => new NhlGoalPointDto(
                g.TeamAbbreviation!, g.PlayerName ?? "Unknown", g.Assist1PlayerName, g.Assist2PlayerName,
                g.XCoord!.Value, g.YCoord!.Value, g.Period, g.TimeInPeriod,
                g.ShotType ?? "wrist", NhlSituationFormatter.FormatStrength(g.SituationCode)))
            .ToList();

        (int Assisted, int Total, List<NhlAssistDuoDto> Duos, List<NhlFeederSummaryDto> Feeders, List<NhlFinisherSummaryDto> Finishers) BuildTeam(string teamAbbr)
        {
            var tGoals = goals.Where(g => string.Equals(g.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase)).ToList();
            var duoMap = new Dictionary<(string Passer, string Scorer), (int Prim, int Sec)>();
            var feederMap = new Dictionary<string, (int Prim, int Sec, Dictionary<string, int> Targets)>(StringComparer.OrdinalIgnoreCase);
            var finisherMap = new Dictionary<string, (int Goals, int Assisted, Dictionary<string, int> Feeders)>(StringComparer.OrdinalIgnoreCase);

            var assisted = 0;
            foreach (var g in tGoals)
            {
                var scorer = string.IsNullOrWhiteSpace(g.PlayerName) ? "Unknown" : g.PlayerName;
                var hasAssist = !string.IsNullOrWhiteSpace(g.Assist1PlayerName) || !string.IsNullOrWhiteSpace(g.Assist2PlayerName);
                if (hasAssist) assisted++;

                if (!finisherMap.TryGetValue(scorer, out var fCur))
                    fCur = (0, 0, new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));
                fCur.Goals++;
                if (hasAssist) fCur.Assisted++;

                void AddPass(string? passer, bool isPrimary)
                {
                    if (string.IsNullOrWhiteSpace(passer)) return;
                    var d = duoMap.GetValueOrDefault((passer, scorer));
                    duoMap[(passer, scorer)] = isPrimary ? (d.Prim + 1, d.Sec) : (d.Prim, d.Sec + 1);

                    if (!feederMap.TryGetValue(passer, out var pCur))
                        pCur = (0, 0, new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));
                    if (isPrimary) pCur.Prim++;
                    else pCur.Sec++;
                    pCur.Targets[scorer] = pCur.Targets.GetValueOrDefault(scorer) + 1;
                    feederMap[passer] = pCur;

                    fCur.Feeders[passer] = fCur.Feeders.GetValueOrDefault(passer) + 1;
                }

                AddPass(g.Assist1PlayerName, true);
                AddPass(g.Assist2PlayerName, false);
                finisherMap[scorer] = fCur;
            }

            var duos = duoMap
                .Select(kv => new NhlAssistDuoDto(teamAbbr, kv.Key.Passer, kv.Key.Scorer, kv.Value.Prim + kv.Value.Sec, kv.Value.Prim, kv.Value.Sec))
                .OrderByDescending(d => d.AssistsCount).ThenByDescending(d => d.PrimaryCount)
                .Take(6).ToList();

            var feeders = feederMap
                .Select(kv =>
                {
                    var top = string.Join(", ", kv.Value.Targets.OrderByDescending(t => t.Value).Take(2).Select(t => $"{t.Key} ({t.Value})"));
                    return new NhlFeederSummaryDto(teamAbbr, kv.Key, kv.Value.Prim + kv.Value.Sec, kv.Value.Prim, kv.Value.Sec,
                        string.IsNullOrEmpty(top) ? null : $"→ {top}");
                })
                .OrderByDescending(f => f.TotalAssists).ThenByDescending(f => f.PrimaryAssists)
                .Take(6).ToList();

            var finishers = finisherMap
                .Select(kv =>
                {
                    var top = string.Join(", ", kv.Value.Feeders.OrderByDescending(f => f.Value).Take(2).Select(f => $"{f.Key} ({f.Value})"));
                    return new NhlFinisherSummaryDto(teamAbbr, kv.Key, kv.Value.Goals, kv.Value.Assisted,
                        string.IsNullOrEmpty(top) ? null : $"← {top}");
                })
                .OrderByDescending(f => f.Goals).ThenByDescending(f => f.AssistedGoals)
                .Take(6).ToList();

            return (assisted, tGoals.Count, duos, feeders, finishers);
        }

        var away = BuildTeam(awayTeam);
        var home = BuildTeam(homeTeam);

        return new NhlAssistWebDto(
            away.Assisted, away.Total, home.Assisted, home.Total,
            away.Duos, home.Duos, away.Feeders, home.Feeders, away.Finishers, home.Finishers, goalPoints);
    }

    private static IReadOnlyList<NhlMiddleOutStatRow> BuildMiddleOut(
        string awayTeam,
        string homeTeam,
        int awayScore,
        int homeScore,
        IReadOnlyList<NhlPbpInput> events,
        IReadOnlyList<NhlShotInput> shots,
        NhlProcessLuckSummaryDto process,
        NhlFourPillarsSummaryDto pillars)
    {
        var rows = new List<NhlMiddleOutStatRow>();

        void AddRow(string label, double awayVal, double homeVal, string fmt = "0", bool lowerIsBetter = false)
        {
            var max = Math.Max(0.01, Math.Max(awayVal, homeVal));
            var awayPct = Math.Clamp(awayVal / max * 100.0, 4.0, 100.0);
            var homePct = Math.Clamp(homeVal / max * 100.0, 4.0, 100.0);
            var awayLeads = lowerIsBetter ? awayVal < homeVal : awayVal > homeVal;
            var homeLeads = lowerIsBetter ? homeVal < awayVal : homeVal > awayVal;
            rows.Add(new NhlMiddleOutStatRow(label, awayVal.ToString(fmt), homeVal.ToString(fmt), awayPct, homePct, awayLeads, homeLeads));
        }

        AddRow("Goals", awayScore, homeScore);
        AddRow("xG", process.Away.ExpectedGoals, process.Home.ExpectedGoals, "0.00");
        AddRow("SOG", process.Away.ShotsOnGoal, process.Home.ShotsOnGoal);
        AddRow("SH%", pillars.Away.ShootingPct, pillars.Home.ShootingPct, "0.0");
        AddRow("SV%", pillars.Away.SavePct, pillars.Home.SavePct, "0.0");
        AddRow("PP Goals", pillars.Away.PpGoals, pillars.Home.PpGoals);
        AddRow("FO%", pillars.Away.FaceoffPct, pillars.Home.FaceoffPct, "0.0");
        AddRow("HIT", pillars.Away.Hits, pillars.Home.Hits);
        AddRow("BLK", pillars.Away.BlockedShots, pillars.Home.BlockedShots);

        return rows;
    }

    private static (int LeadChanges, int MaxAway, int MaxHome) ComputeLeadStats(IReadOnlyList<NhlScoreFlowPointDto> points)
    {
        int leadChanges = 0, maxAway = 0, maxHome = 0, prevSign = 0;
        foreach (var p in points)
        {
            if (p.HomeMargin > maxHome) maxHome = p.HomeMargin;
            if (-p.HomeMargin > maxAway) maxAway = -p.HomeMargin;
            var sign = Math.Sign(p.HomeMargin);
            if (sign != 0)
            {
                if (prevSign != 0 && sign != prevSign) leadChanges++;
                prevSign = sign;
            }
        }
        return (leadChanges, maxAway, maxHome);
    }

    private static IReadOnlyList<NhlGameHighlightDto> BuildHighlights(
        string awayTeam,
        string homeTeam,
        int awayScore,
        int homeScore,
        IReadOnlyList<NhlPbpInput> events,
        NhlProcessLuckSummaryDto process,
        NhlScoreFlowRiverDto flow,
        int leadChanges)
    {
        var list = new List<NhlGameHighlightDto>();
        if (leadChanges >= 2)
            list.Add(new("Momentum", $"{leadChanges} Lead Changes", "Back-and-forth battle with multiple momentum swings.", null));

        foreach (var run in flow.Runs.Take(2))
            list.Add(new("Run", run.Label, $"{run.TeamAbbreviation} rattled off {run.GoalsScored} unanswered goals.", null));

        var gwg = events.LastOrDefault(e => e.EventType == "goal");
        if (gwg is not null)
            list.Add(new("Clincher", $"Final Goal: {gwg.PlayerName ?? gwg.TeamAbbreviation}", $"{gwg.Description} ({NhlSituationFormatter.FormatPeriod(gwg.Period)} {gwg.TimeInPeriod})", gwg.EventId));

        if (Math.Abs(process.Away.GoalieGsax) >= 0.8 || Math.Abs(process.Home.GoalieGsax) >= 0.8)
        {
            var best = process.Home.GoalieGsax >= process.Away.GoalieGsax ? process.Home : process.Away;
            list.Add(new("Goaltending", $"{best.TeamAbbreviation} {best.GoalieGsax:+0.00;-0.00} GSAx",
                $"{best.TeamAbbreviation} netminders allowed {best.TeamAbbreviation switch { _ => best == process.Home ? awayScore : homeScore }} goals vs {(best == process.Home ? process.Away.ExpectedGoals : process.Home.ExpectedGoals):0.00} xG.", null));
        }

        return list;
    }
}
