using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Chalkboard.Core.Nba;

/// <summary>
/// Pure domain engine that transforms raw Play-by-Play events + box score logs into a
/// 30-second visual "Game DNA" storyboard: Score-Flow River, Rotation Stints,
/// Process vs. Luck (xFG PTS), and Assist-Web court connections.
/// </summary>
public static partial class GameDnaEngine
{
    [GeneratedRegex(@"^SUB:\s*(.+?)\s+FOR\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex SubRegex();

    [GeneratedRegex(@"\(([^()]+?)\s+\d+\s+AST\)", RegexOptions.IgnoreCase)]
    private static partial Regex AssistRegex();

    [GeneratedRegex(@"PT(?:(?<m>\d+)M)?(?:(?<s>\d+(?:\.\d+)?)S)?", RegexOptions.IgnoreCase)]
    private static partial Regex IsoClockRegex();

    private static readonly IReadOnlyDictionary<string, double> FallbackZoneFgPct =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            [CourtZoneId.Rim] = 63.0,
            [CourtZoneId.Paint] = 44.0,
            [CourtZoneId.LeftMid] = 41.0,
            [CourtZoneId.RightMid] = 41.0,
            [CourtZoneId.LeftCorner3] = 38.5,
            [CourtZoneId.RightCorner3] = 38.5,
            [CourtZoneId.AboveBreak3] = 35.5
        };

    public static GameDnaDto Analyze(
        string gameId,
        string awayAbbr,
        string homeAbbr,
        string? awayNickname,
        string? homeNickname,
        int awayFinal,
        int homeFinal,
        IReadOnlyList<GameDnaPbpInput> events,
        IReadOnlyList<PlayerGameLogDto> gameLogs,
        LeagueSpatialSummaryDto? leagueSpatial)
    {
        var ordered = events
            .OrderBy(e => e.Period)
            .ThenBy(e => ComputeElapsedSeconds(e.Period, e.SecondsRemaining, e.Clock))
            .ThenBy(e => e.ActionNumber)
            .ToList();

        var maxPeriod = ordered.Count > 0 ? Math.Max(4, ordered.Max(e => e.Period)) : 4;
        var totalGameSec = GetPeriodEndSeconds(maxPeriod);

        var scoreFlow = BuildScoreFlowRiver(
            ordered, awayAbbr, homeAbbr, awayNickname, homeNickname, awayFinal, homeFinal, maxPeriod, totalGameSec);
        var rotations = BuildRotationGantt(
            ordered, awayAbbr, homeAbbr, gameLogs, maxPeriod, totalGameSec);
        var processLuck = BuildProcessLuck(
            ordered, awayAbbr, homeAbbr, awayFinal, homeFinal, leagueSpatial);
        var assistWeb = BuildAssistWeb(ordered, awayAbbr, homeAbbr);

        return new GameDnaDto(
            GameId: gameId,
            AwayTeam: awayAbbr,
            HomeTeam: homeAbbr,
            AwayScore: awayFinal,
            HomeScore: homeFinal,
            ScoreFlow: scoreFlow,
            Rotations: rotations,
            ProcessLuck: processLuck,
            AssistWeb: assistWeb);
    }

    public static double ComputeElapsedSeconds(int period, double? secondsRemaining, string clock)
    {
        var p = Math.Max(1, period);
        var periodLen = p <= 4 ? 720.0 : 300.0;
        var periodStart = GetPeriodStartSeconds(p);

        var rem = secondsRemaining ?? ParseClockSeconds(clock) ?? 0.0;
        var elapsedInPeriod = Math.Clamp(periodLen - rem, 0.0, periodLen);
        return periodStart + elapsedInPeriod;
    }

    private static double GetPeriodStartSeconds(int period) =>
        period <= 4 ? (period - 1) * 720.0 : 2880.0 + (period - 5) * 300.0;

    private static double GetPeriodEndSeconds(int period) =>
        period <= 4 ? period * 720.0 : 2880.0 + (period - 4) * 300.0;

    private static double? ParseClockSeconds(string? clock)
    {
        if (string.IsNullOrWhiteSpace(clock))
        {
            return null;
        }

        var m = IsoClockRegex().Match(clock);
        if (!m.Success)
        {
            return null;
        }

        var mins = m.Groups["m"].Success ? int.Parse(m.Groups["m"].Value, CultureInfo.InvariantCulture) : 0;
        var secs = m.Groups["s"].Success ? double.Parse(m.Groups["s"].Value, CultureInfo.InvariantCulture) : 0.0;
        return mins * 60.0 + secs;
    }

    // =========================================================================
    // 1. Score-Flow & Leverage River
    // =========================================================================

    private static ScoreFlowRiverDto BuildScoreFlowRiver(
        List<GameDnaPbpInput> ordered,
        string awayAbbr,
        string homeAbbr,
        string? awayNickname,
        string? homeNickname,
        int awayFinal,
        int homeFinal,
        int maxPeriod,
        double totalGameSec)
    {
        var points = new List<ScoreFlowPointDto>
        {
            new(0.0, 1, "12:00", 0, 0, 0, false)
        };

        var timeouts = new List<TimeoutPinDto>();
        var challenges = new List<ChallengePinDto>();

        var lastHome = 0;
        var lastAway = 0;
        double? clutchStart = null;
        double? clutchEnd = null;

        for (var i = 0; i < ordered.Count; i++)
        {
            var ev = ordered[i];
            var rawElapsed = ComputeElapsedSeconds(ev.Period, ev.SecondsRemaining, ev.Clock);
            var elapsed = Math.Max(rawElapsed, points[^1].ElapsedSeconds);
            var clockDisp = PlayByPlayPlayMatcher.FormatClock(ev.Clock);

            if (ev.IsClutch)
            {
                clutchStart ??= elapsed;
                clutchEnd = elapsed;
            }

            if (ev.ScoreHome >= lastHome
                && ev.ScoreAway >= lastAway
                && (ev.ScoreHome > lastHome || ev.ScoreAway > lastAway))
            {
                lastHome = ev.ScoreHome;
                lastAway = ev.ScoreAway;
                var pt = new ScoreFlowPointDto(
                    elapsed,
                    ev.Period,
                    clockDisp,
                    ev.ScoreHome,
                    ev.ScoreAway,
                    ev.ScoreHome - ev.ScoreAway,
                    ev.IsClutch);

                if (Math.Abs(elapsed - points[^1].ElapsedSeconds) < 0.01)
                {
                    points[^1] = pt;
                }
                else
                {
                    points.Add(pt);
                }
            }
            else if (string.Equals(ev.ActionType, "period", StringComparison.OrdinalIgnoreCase)
                     && string.Equals(ev.SubType, "end", StringComparison.OrdinalIgnoreCase))
            {
                var pEnd = Math.Max(GetPeriodEndSeconds(ev.Period), points[^1].ElapsedSeconds);
                if (Math.Abs(pEnd - points[^1].ElapsedSeconds) >= 0.01)
                {
                    points.Add(new ScoreFlowPointDto(pEnd, ev.Period, "00:00", lastHome, lastAway, lastHome - lastAway, ev.IsClutch));
                }
            }

            if (string.Equals(ev.ActionType, "Timeout", StringComparison.OrdinalIgnoreCase))
            {
                var (toTeam, isHome) = AttributeTimeoutTeam(ev.TeamAbbreviation, ev.Description, awayAbbr, homeAbbr, awayNickname, homeNickname);
                var (atoPts, atoLabel) = ComputeAtoOutcome(ordered, i, toTeam, isHome);
                var stoppedRun = DidOpponentHaveRecentRun(ordered, i, elapsed, isHome);

                timeouts.Add(new TimeoutPinDto(
                    ElapsedSeconds: elapsed,
                    Period: ev.Period,
                    ClockDisplay: clockDisp,
                    TeamAbbreviation: toTeam,
                    IsHome: isHome,
                    AtoPointsScored: atoPts,
                    AtoOutcomeLabel: atoLabel,
                    StoppedOpponentRun: stoppedRun));
            }
            else if (string.Equals(ev.ActionType, "Instant Replay", StringComparison.OrdinalIgnoreCase)
                     && ev.SubType is not null
                     && ev.SubType.Contains("Challenge", StringComparison.OrdinalIgnoreCase))
            {
                var overturned = ev.SubType.Contains("Overturn", StringComparison.OrdinalIgnoreCase);
                challenges.Add(new ChallengePinDto(
                    ElapsedSeconds: elapsed,
                    Period: ev.Period,
                    ClockDisplay: clockDisp,
                    Overturned: overturned,
                    Label: overturned ? "Challenge Overturned" : "Challenge Stands"));
            }
        }

        if (points[^1].ElapsedSeconds < totalGameSec || points[^1].HomeMargin != homeFinal - awayFinal)
        {
            points.Add(new ScoreFlowPointDto(totalGameSec, maxPeriod, "00:00", homeFinal, awayFinal, homeFinal - awayFinal, false));
        }

        var runs = DetectTopRuns(points, awayAbbr, homeAbbr);
        var maxAbsMargin = Math.Max(8, points.Max(p => Math.Abs(p.HomeMargin)));

        return new ScoreFlowRiverDto(
            TotalGameSeconds: totalGameSec,
            MaxPeriod: maxPeriod,
            MaxAbsMargin: maxAbsMargin,
            Points: points,
            Runs: runs,
            Timeouts: timeouts,
            Challenges: challenges,
            ClutchStartSec: clutchStart,
            ClutchEndSec: clutchEnd);
    }

    private static (string? Team, bool? IsHome) AttributeTimeoutTeam(
        string? rawTeam,
        string description,
        string awayAbbr,
        string homeAbbr,
        string? awayNickname,
        string? homeNickname)
    {
        if (!string.IsNullOrWhiteSpace(rawTeam))
        {
            if (string.Equals(rawTeam, homeAbbr, StringComparison.OrdinalIgnoreCase)) return (homeAbbr, true);
            if (string.Equals(rawTeam, awayAbbr, StringComparison.OrdinalIgnoreCase)) return (awayAbbr, false);
        }

        if (!string.IsNullOrWhiteSpace(homeNickname) && MatchesNickname(description, homeNickname))
        {
            return (homeAbbr, true);
        }
        if (!string.IsNullOrWhiteSpace(awayNickname) && MatchesNickname(description, awayNickname))
        {
            return (awayAbbr, false);
        }

        return (null, null);
    }

    private static bool MatchesNickname(string description, string nickname)
    {
        if (description.Contains(nickname, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Handle "Trail Blazers" vs "Blazers", "76ers" vs "Sixers"
        var lastWord = nickname.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        return !string.IsNullOrWhiteSpace(lastWord)
               && description.Contains(lastWord, StringComparison.OrdinalIgnoreCase);
    }

    private static (int Points, string Label) ComputeAtoOutcome(
        List<GameDnaPbpInput> ordered,
        int timeoutIdx,
        string? toTeam,
        bool? isHome)
    {
        if (string.IsNullOrWhiteSpace(toTeam) || !isHome.HasValue)
        {
            return (0, "ATO: —");
        }

        var timeoutEv = ordered[timeoutIdx];
        var baseScore = isHome.Value ? timeoutEv.ScoreHome : timeoutEv.ScoreAway;
        var pts = 0;

        for (var j = timeoutIdx + 1; j < Math.Min(ordered.Count, timeoutIdx + 10); j++)
        {
            var next = ordered[j];
            if (next.Period != timeoutEv.Period)
            {
                break;
            }

            if (string.Equals(next.ActionType, "Substitution", StringComparison.OrdinalIgnoreCase)
                || string.Equals(next.ActionType, "Timeout", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var isSameTeam = string.Equals(next.TeamAbbreviation, toTeam, StringComparison.OrdinalIgnoreCase);
            var curScore = isHome.Value ? next.ScoreHome : next.ScoreAway;
            if (curScore > baseScore)
            {
                pts += curScore - baseScore;
                baseScore = curScore;
                // Keep scanning free throws on same possession
                if (string.Equals(next.ActionType, "Made Shot", StringComparison.OrdinalIgnoreCase))
                {
                    return (pts, $"ATO: +{pts} PTS");
                }
                continue;
            }

            if (!isSameTeam && (next.IsFieldGoal || string.Equals(next.ActionType, "Turnover", StringComparison.OrdinalIgnoreCase)))
            {
                break;
            }

            if (isSameTeam && (string.Equals(next.ActionType, "Missed Shot", StringComparison.OrdinalIgnoreCase)
                               || string.Equals(next.ActionType, "Turnover", StringComparison.OrdinalIgnoreCase)))
            {
                return (pts, pts > 0 ? $"ATO: +{pts} PTS" : "ATO: 0 PTS");
            }
        }

        return (pts, pts > 0 ? $"ATO: +{pts} PTS" : "ATO: 0 PTS");
    }

    private static bool DidOpponentHaveRecentRun(
        List<GameDnaPbpInput> ordered,
        int timeoutIdx,
        double timeoutElapsed,
        bool? isHome)
    {
        if (!isHome.HasValue)
        {
            return false;
        }

        var toEv = ordered[timeoutIdx];
        var oppScoreAtTo = isHome.Value ? toEv.ScoreAway : toEv.ScoreHome;
        var teamScoreAtTo = isHome.Value ? toEv.ScoreHome : toEv.ScoreAway;

        for (var j = timeoutIdx - 1; j >= 0; j--)
        {
            var prev = ordered[j];
            var prevElapsed = ComputeElapsedSeconds(prev.Period, prev.SecondsRemaining, prev.Clock);
            if (timeoutElapsed - prevElapsed > 120.0)
            {
                var oppGained = oppScoreAtTo - (isHome.Value ? prev.ScoreAway : prev.ScoreHome);
                var teamGained = teamScoreAtTo - (isHome.Value ? prev.ScoreHome : prev.ScoreAway);
                return oppGained >= 6 && oppGained - teamGained >= 5;
            }
        }

        return false;
    }

    private static IReadOnlyList<ScoreFlowRunDto> DetectTopRuns(
        List<ScoreFlowPointDto> points,
        string awayAbbr,
        string homeAbbr)
    {
        var candidates = new List<ScoreFlowRunDto>();
        for (var i = 0; i < points.Count - 1; i++)
        {
            for (var j = i + 1; j < points.Count; j++)
            {
                var dt = points[j].ElapsedSeconds - points[i].ElapsedSeconds;
                if (dt > 360.0) break;

                var dh = points[j].ScoreHome - points[i].ScoreHome;
                var da = points[j].ScoreAway - points[i].ScoreAway;

                if (dh >= 8 && da <= 3 && dh - da >= 7)
                {
                    candidates.Add(new ScoreFlowRunDto(homeAbbr, true, points[i].ElapsedSeconds, points[j].ElapsedSeconds, dh, da, $"{dh}-{da} {homeAbbr}"));
                }
                else if (da >= 8 && dh <= 3 && da - dh >= 7)
                {
                    candidates.Add(new ScoreFlowRunDto(awayAbbr, false, points[i].ElapsedSeconds, points[j].ElapsedSeconds, da, dh, $"{da}-{dh} {awayAbbr}"));
                }
            }
        }

        // Greedy non-overlapping top 4 runs by margin (with 120s visual buffer on same side)
        var selected = new List<ScoreFlowRunDto>();
        foreach (var run in candidates.OrderByDescending(r => r.TeamPoints - r.OpponentPoints).ThenBy(r => r.EndElapsedSec - r.StartElapsedSec))
        {
            var overlaps = selected.Any(s =>
            {
                var pad = s.IsHome == run.IsHome ? 120.0 : 0.0;
                return !(run.EndElapsedSec + pad <= s.StartElapsedSec || run.StartElapsedSec >= s.EndElapsedSec + pad);
            });
            if (overlaps)
            {
                continue;
            }

            selected.Add(run);
            if (selected.Count >= 4) break;
        }

        return selected.OrderBy(r => r.StartElapsedSec).ToList();
    }

    // =========================================================================
    // 2. Rotation & Stint Gantt Reconstruction
    // =========================================================================

    private static RotationGanttDto BuildRotationGantt(
        List<GameDnaPbpInput> ordered,
        string awayAbbr,
        string homeAbbr,
        IReadOnlyList<PlayerGameLogDto> gameLogs,
        int maxPeriod,
        double totalGameSec)
    {
        var awayRows = BuildTeamRotationRows(ordered, awayAbbr, isHomeTeam: false, gameLogs, maxPeriod);
        var homeRows = BuildTeamRotationRows(ordered, homeAbbr, isHomeTeam: true, gameLogs, maxPeriod);

        return new RotationGanttDto(totalGameSec, maxPeriod, awayRows, homeRows);
    }

    private sealed class PlayerIdentity
    {
        public required string Key { get; init; }
        public required string DisplayName { get; set; }
        public string? BoxLastName { get; set; }
        public double? BoxMinutes { get; set; }
        public int? BoxPlusMinus { get; set; }
    }

    private static IReadOnlyList<PlayerRotationRowDto> BuildTeamRotationRows(
        List<GameDnaPbpInput> ordered,
        string teamAbbr,
        bool isHomeTeam,
        IReadOnlyList<PlayerGameLogDto> gameLogs,
        int maxPeriod)
    {
        var registry = new Dictionary<string, PlayerIdentity>(StringComparer.OrdinalIgnoreCase);

        foreach (var log in gameLogs.Where(l => string.Equals(l.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase)))
        {
            var key = $"id:{log.PlayerId}";
            registry[key] = new PlayerIdentity
            {
                Key = key,
                DisplayName = log.PlayerName,
                BoxLastName = ExtractLastName(log.PlayerName),
                BoxMinutes = log.Minutes,
                BoxPlusMinus = log.PlusMinus
            };
        }

        // Also register any PBP players missing from box score logs
        foreach (var ev in ordered)
        {
            if (!string.Equals(ev.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase)) continue;
            if (ev.PlayerId.HasValue && ev.PlayerId.Value > 0)
            {
                var key = $"id:{ev.PlayerId.Value}";
                if (!registry.ContainsKey(key) && !string.IsNullOrWhiteSpace(ev.PlayerName))
                {
                    registry[key] = new PlayerIdentity
                    {
                        Key = key,
                        DisplayName = ev.PlayerName,
                        BoxLastName = ExtractLastName(ev.PlayerName)
                    };
                }
            }
        }

        string ResolvePlayerKey(int? playerId, string? tokenOrName)
        {
            if (playerId.HasValue && playerId.Value > 0)
            {
                var idKey = $"id:{playerId.Value}";
                if (registry.ContainsKey(idKey)) return idKey;
            }

            var normToken = NormalizeToken(tokenOrName);
            if (string.IsNullOrWhiteSpace(normToken))
            {
                return $"unknown:{teamAbbr}";
            }

            // 1. Exact full-name or short-name match
            var exact = registry.Values.FirstOrDefault(p =>
                string.Equals(NormalizeToken(p.DisplayName), normToken, StringComparison.Ordinal));
            if (exact is not null) return exact.Key;

            // 2. Token like "Ja. Green" or "J. Green" or "Porter Jr." vs box score "Jalen Green", "Michael Porter Jr."
            var tokenParts = normToken.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var tokenLast = ExtractLastName(normToken);
            var tokenFirstPrefix = tokenParts.Length >= 2 ? tokenParts[0].TrimEnd('.') : null;

            var candidates = registry.Values
                .Where(p => string.Equals(NormalizeToken(p.BoxLastName), tokenLast, StringComparison.Ordinal))
                .ToList();

            if (candidates.Count == 1)
            {
                return candidates[0].Key;
            }

            if (candidates.Count > 1 && !string.IsNullOrWhiteSpace(tokenFirstPrefix))
            {
                var disambiguated = candidates.FirstOrDefault(c =>
                    NormalizeToken(c.DisplayName).StartsWith(tokenFirstPrefix, StringComparison.Ordinal));
                if (disambiguated is not null)
                {
                    return disambiguated.Key;
                }
            }

            var synKey = $"name:{normToken}";
            if (!registry.ContainsKey(synKey))
            {
                registry[synKey] = new PlayerIdentity
                {
                    Key = synKey,
                    DisplayName = tokenOrName!.Trim(),
                    BoxLastName = tokenLast
                };
            }

            return synKey;
        }

        var stintsByPlayer = new Dictionary<string, List<PlayerStintDto>>(StringComparer.OrdinalIgnoreCase);
        var q1Starters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var closers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var prevPeriodHome = 0;
        var prevPeriodAway = 0;

        for (var period = 1; period <= maxPeriod; period++)
        {
            var periodEvents = ordered.Where(e => e.Period == period).ToList();
            var pStart = GetPeriodStartSeconds(period);
            var pEnd = GetPeriodEndSeconds(period);

            // Pass 1: infer period starters for this team
            var enteredViaSub = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var starters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var ev in periodEvents)
            {
                if (!string.Equals(ev.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase)) continue;

                if (string.Equals(ev.ActionType, "Substitution", StringComparison.OrdinalIgnoreCase))
                {
                    var m = SubRegex().Match(ev.Description);
                    if (m.Success)
                    {
                        var inKey = ResolvePlayerKey(null, m.Groups[1].Value);
                        var outKey = ResolvePlayerKey(ev.PlayerId, m.Groups[2].Value);
                        if (!enteredViaSub.Contains(outKey))
                        {
                            starters.Add(outKey);
                        }
                        enteredViaSub.Add(inKey);
                    }
                }
                else if (ev.PlayerId.HasValue && ev.PlayerId.Value > 0)
                {
                    var pKey = ResolvePlayerKey(ev.PlayerId, ev.PlayerName);
                    if (!enteredViaSub.Contains(pKey))
                    {
                        starters.Add(pKey);
                    }
                }
            }

            if (period == 1)
            {
                foreach (var s in starters) q1Starters.Add(s);
            }

            // Pass 2: simulate stints
            var active = new Dictionary<string, (double StartSec, int StartTeam, int StartOpp)>(StringComparer.OrdinalIgnoreCase);
            var initTeamScore = isHomeTeam ? prevPeriodHome : prevPeriodAway;
            var initOppScore = isHomeTeam ? prevPeriodAway : prevPeriodHome;

            foreach (var s in starters)
            {
                active[s] = (pStart, initTeamScore, initOppScore);
            }

            var endHome = prevPeriodHome;
            var endAway = prevPeriodAway;

            foreach (var ev in periodEvents)
            {
                endHome = ev.ScoreHome;
                endAway = ev.ScoreAway;

                if (!string.Equals(ev.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(ev.ActionType, "Substitution", StringComparison.OrdinalIgnoreCase)) continue;

                var m = SubRegex().Match(ev.Description);
                if (!m.Success) continue;

                var elapsed = ComputeElapsedSeconds(ev.Period, ev.SecondsRemaining, ev.Clock);
                var curTeam = isHomeTeam ? ev.ScoreHome : ev.ScoreAway;
                var curOpp = isHomeTeam ? ev.ScoreAway : ev.ScoreHome;

                var inKey = ResolvePlayerKey(null, m.Groups[1].Value);
                var outKey = ResolvePlayerKey(ev.PlayerId, m.Groups[2].Value);

                if (active.TryGetValue(outKey, out var outStint))
                {
                    if (elapsed > outStint.StartSec + 0.5)
                    {
                        var pm = (curTeam - outStint.StartTeam) - (curOpp - outStint.StartOpp);
                        AddStint(stintsByPlayer, outKey, new PlayerStintDto(outStint.StartSec, elapsed, period, pm));
                    }
                    active.Remove(outKey);
                }

                if (!active.ContainsKey(inKey))
                {
                    active[inKey] = (elapsed, curTeam, curOpp);
                }
            }

            // Close all remaining stints at period end
            var endTeam = isHomeTeam ? endHome : endAway;
            var endOpp = isHomeTeam ? endAway : endHome;
            foreach (var (pKey, st) in active)
            {
                if (pEnd > st.StartSec + 0.5)
                {
                    var pm = (endTeam - st.StartTeam) - (endOpp - st.StartOpp);
                    AddStint(stintsByPlayer, pKey, new PlayerStintDto(st.StartSec, pEnd, period, pm));
                }

                if (period == maxPeriod)
                {
                    closers.Add(pKey);
                }
            }

            prevPeriodHome = endHome;
            prevPeriodAway = endAway;
        }

        var rows = new List<PlayerRotationRowDto>();
        foreach (var (pKey, stints) in stintsByPlayer)
        {
            if (pKey.StartsWith("unknown:", StringComparison.Ordinal)) continue;
            var identity = registry.GetValueOrDefault(pKey);
            var pbpMinutes = Math.Round(stints.Sum(s => s.EndElapsedSec - s.StartElapsedSec) / 60.0, 1);
            var totalMin = identity?.BoxMinutes ?? pbpMinutes;
            if (totalMin < 1.0 && pbpMinutes < 1.0) continue;

            var gamePm = identity?.BoxPlusMinus ?? stints.Sum(s => s.PlusMinus);
            rows.Add(new PlayerRotationRowDto(
                PlayerKey: pKey,
                DisplayName: identity?.DisplayName ?? pKey,
                TeamAbbreviation: teamAbbr,
                TotalMinutes: totalMin,
                GamePlusMinus: gamePm,
                IsCloser: closers.Contains(pKey),
                IsStarter: q1Starters.Contains(pKey),
                Stints: stints));
        }

        return rows
            .OrderByDescending(r => r.TotalMinutes)
            .ThenByDescending(r => r.IsStarter)
            .Take(11)
            .ToList();
    }

    private static void AddStint(
        Dictionary<string, List<PlayerStintDto>> map,
        string key,
        PlayerStintDto stint)
    {
        if (!map.TryGetValue(key, out var list))
        {
            list = [];
            map[key] = list;
        }
        list.Add(stint);
    }

    private static string ExtractLastName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var norm = NormalizeToken(name);
        var parts = norm.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return string.Empty;
        if (parts.Length >= 2 && parts[^1] is "jr" or "sr" or "ii" or "iii" or "iv")
        {
            return $"{parts[^2]} {parts[^1]}";
        }
        return parts[^1];
    }

    private static string NormalizeToken(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var decomposed = text.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }
        return sb.ToString().Replace(".", string.Empty).Replace("'", string.Empty).Replace("-", " ").Trim();
    }

    // =========================================================================
    // 3. Process vs. Luck Meter (xFG PTS & xEFG%)
    // =========================================================================

    private static ProcessLuckSummaryDto BuildProcessLuck(
        List<GameDnaPbpInput> ordered,
        string awayAbbr,
        string homeAbbr,
        int awayFinal,
        int homeFinal,
        LeagueSpatialSummaryDto? leagueSpatial)
    {
        var away = ComputeTeamProcessLuck(ordered, awayAbbr, awayFinal, leagueSpatial);
        var home = ComputeTeamProcessLuck(ordered, homeAbbr, homeFinal, leagueSpatial);

        var homeWon = homeFinal >= awayFinal;
        var winner = homeWon ? home : away;
        var loser = homeWon ? away : home;

        var xDiff = Math.Round(winner.ExpectedFgPts - loser.ExpectedFgPts, 1);
        var luckDiff = Math.Round(winner.ShotMakingPtsDelta - loser.ShotMakingPtsDelta, 1);

        string badge;
        string detail;
        if (xDiff >= 4.0)
        {
            badge = "Won on Process";
            detail = $"{winner.TeamAbbreviation} generated +{xDiff:0.0} expected FG pts from higher-quality shot locations.";
        }
        else if (luckDiff >= 5.0)
        {
            badge = "Hot Shooting";
            detail = $"{winner.TeamAbbreviation} outshot zone expectations by +{luckDiff:0.0} net FG pts.";
        }
        else if (xDiff <= -4.0)
        {
            badge = "Stole One";
            detail = $"{loser.TeamAbbreviation} won shot quality (+{Math.Abs(xDiff):0.0} xFG pts), but {winner.TeamAbbreviation} overcame it.";
        }
        else
        {
            badge = "Even Battle";
            detail = $"Shot quality was razor-thin ({awayAbbr} {away.ExpectedFgPts:0.0} vs {homeAbbr} {home.ExpectedFgPts:0.0} xFG pts).";
        }

        return new ProcessLuckSummaryDto(away, home, badge, detail);
    }

    private static TeamProcessLuckDto ComputeTeamProcessLuck(
        List<GameDnaPbpInput> ordered,
        string teamAbbr,
        int teamFinalScore,
        LeagueSpatialSummaryDto? leagueSpatial)
    {
        var fga = 0;
        var fgm = 0;
        var fg3m = 0;
        var actualPts = 0;
        var expectedPts = 0.0;

        var buckets = new Dictionary<string, (int Made, int Att, int ActPts, double ExpPts)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Rim"] = (0, 0, 0, 0.0),
            ["Paint/Mid"] = (0, 0, 0, 0.0),
            ["3PT"] = (0, 0, 0, 0.0)
        };

        foreach (var ev in ordered)
        {
            if (!ev.IsFieldGoal || !string.Equals(ev.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            fga++;
            var isThree = ev.Description.Contains("3PT", StringComparison.OrdinalIgnoreCase);
            var made = string.Equals(ev.ShotResult, "Made", StringComparison.OrdinalIgnoreCase);
            var ptVal = isThree ? 3 : 2;
            var actShotPts = made ? ptVal : 0;

            if (made)
            {
                fgm++;
                if (isThree) fg3m++;
                actualPts += ptVal;
            }

            var zone = ev.XLegacy.HasValue && ev.YLegacy.HasValue
                ? PbpSpatialEngine.ClassifyZone(ev.XLegacy.Value, ev.YLegacy.Value, ev.Description)
                : (isThree ? CourtZoneId.AboveBreak3 : CourtZoneId.Paint);

            var baseFg = leagueSpatial is not null && leagueSpatial.Baselines.TryGetValue(zone, out var b)
                ? b.FgPct
                : FallbackZoneFgPct.GetValueOrDefault(zone, 45.0);

            var expShotPts = (baseFg / 100.0) * ptVal;
            expectedPts += expShotPts;

            var bucketKey = zone == CourtZoneId.Rim ? "Rim" : isThree ? "3PT" : "Paint/Mid";
            var cur = buckets[bucketKey];
            buckets[bucketKey] = (cur.Made + (made ? 1 : 0), cur.Att + 1, cur.ActPts + actShotPts, cur.ExpPts + expShotPts);
        }

        var expRounded = Math.Round(expectedPts, 1);
        var actualEfg = fga > 0 ? Math.Round((fgm + 0.5 * fg3m) * 100.0 / fga, 1) : 0.0;
        var expEfg = fga > 0 ? Math.Round(expectedPts * 50.0 / fga, 1) : 0.0;
        var ftPts = Math.Max(0, teamFinalScore - actualPts);

        var zoneSplits = new[] { "Rim", "Paint/Mid", "3PT" }
            .Select(k =>
            {
                var (m, a, act, exp) = buckets[k];
                return new ZoneProcessSplitDto(
                    Label: k,
                    Made: m,
                    Attempts: a,
                    ActualPts: act,
                    ExpectedPts: Math.Round(exp, 1),
                    PtsDelta: Math.Round(act - exp, 1));
            })
            .ToList();

        return new TeamProcessLuckDto(
            TeamAbbreviation: teamAbbr,
            Fga: fga,
            Fgm: fgm,
            Fg3m: fg3m,
            ActualFgPts: actualPts,
            ExpectedFgPts: expRounded,
            ShotMakingPtsDelta: Math.Round(actualPts - expRounded, 1),
            ActualEfgPct: actualEfg,
            ExpectedEfgPct: expEfg,
            EfgDelta: Math.Round(actualEfg - expEfg, 1),
            FreeThrowPts: ftPts,
            TotalPts: teamFinalScore > 0 ? teamFinalScore : actualPts + ftPts,
            ZoneSplits: zoneSplits);
    }

    // =========================================================================
    // 4. Assist-Web Mini-Court
    // =========================================================================

    private static AssistWebDto BuildAssistWeb(
        List<GameDnaPbpInput> ordered,
        string awayAbbr,
        string homeAbbr)
    {
        var awayMakes = 0;
        var awayAstMakes = 0;
        var awayAstPts = 0;
        var homeMakes = 0;
        var homeAstMakes = 0;
        var homeAstPts = 0;

        var shots = new List<AssistedShotPointDto>();
        var duos = new Dictionary<(string Team, string Passer, string Scorer), (int Count, int Threes, int Rims, int MidPaint, int Pts, double SumX, double SumY)>();
        var passers = new Dictionary<(string Team, string Passer), (int Count, int Pts, int Threes, int Rims)>();

        foreach (var ev in ordered)
        {
            if (!ev.IsFieldGoal || !string.Equals(ev.ShotResult, "Made", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var team = ev.TeamAbbreviation;
            if (string.IsNullOrWhiteSpace(team)) continue;

            var isHome = string.Equals(team, homeAbbr, StringComparison.OrdinalIgnoreCase);
            var isAway = string.Equals(team, awayAbbr, StringComparison.OrdinalIgnoreCase);
            if (!isHome && !isAway) continue;

            if (isHome) homeMakes++;
            else awayMakes++;

            var match = AssistRegex().Match(ev.Description);
            if (!match.Success) continue;

            var passer = match.Groups[1].Value.Trim();
            var scorer = string.IsNullOrWhiteSpace(ev.PlayerName) ? "Scorer" : ev.PlayerName.Trim();
            var isThree = ev.Description.Contains("3PT", StringComparison.OrdinalIgnoreCase);
            var pts = isThree ? 3 : 2;
            var x = ev.XLegacy ?? 0;
            var y = ev.YLegacy ?? 20;
            var isRim = !isThree && (x * x + y * y) <= 2500;
            var isMidPaint = !isThree && !isRim;

            if (isHome)
            {
                homeAstMakes++;
                homeAstPts += pts;
            }
            else
            {
                awayAstMakes++;
                awayAstPts += pts;
            }

            var zoneId = PbpSpatialEngine.ClassifyZone(x, y, ev.Description);
            var zoneLabel = CourtZoneId.All.FirstOrDefault(z => z.Id == zoneId).Label ?? zoneId;
            var clockDisp = PlayByPlayPlayMatcher.FormatClock(ev.Clock);

            shots.Add(new AssistedShotPointDto(team, passer, scorer, x, y, isThree, ev.Period, clockDisp, zoneLabel, pts));

            var key = (team.ToUpperInvariant(), passer, scorer);
            var cur = duos.GetValueOrDefault(key);
            duos[key] = (
                cur.Count + 1,
                cur.Threes + (isThree ? 1 : 0),
                cur.Rims + (isRim ? 1 : 0),
                cur.MidPaint + (isMidPaint ? 1 : 0),
                cur.Pts + pts,
                cur.SumX + x,
                cur.SumY + y);

            var pKey = (team.ToUpperInvariant(), passer);
            var pCur = passers.GetValueOrDefault(pKey);
            passers[pKey] = (
                pCur.Count + 1,
                pCur.Pts + pts,
                pCur.Threes + (isThree ? 1 : 0),
                pCur.Rims + (isRim ? 1 : 0));
        }

        IReadOnlyList<AssistDuoDto> TopDuosFor(string abbr) =>
            duos
                .Where(kvp => string.Equals(kvp.Key.Team, abbr, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(kvp => kvp.Value.Count)
                .ThenByDescending(kvp => kvp.Value.Pts)
                .Take(5)
                .Select(kvp => new AssistDuoDto(
                    TeamAbbreviation: abbr,
                    PasserName: kvp.Key.Passer,
                    ScorerName: kvp.Key.Scorer,
                    Count: kvp.Value.Count,
                    ThreePtCount: kvp.Value.Threes,
                    RimCount: kvp.Value.Rims,
                    MidPaintCount: kvp.Value.MidPaint,
                    PointsCreated: kvp.Value.Pts,
                    AvgX: Math.Round(kvp.Value.SumX / kvp.Value.Count, 1),
                    AvgY: Math.Round(kvp.Value.SumY / kvp.Value.Count, 1)))
                .ToList();

        IReadOnlyList<PasserSummaryDto> TopPassersFor(string abbr) =>
            passers
                .Where(kvp => string.Equals(kvp.Key.Team, abbr, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(kvp => kvp.Value.Count)
                .ThenByDescending(kvp => kvp.Value.Pts)
                .Take(4)
                .Select(kvp => new PasserSummaryDto(
                    TeamAbbreviation: abbr,
                    PasserName: kvp.Key.Passer,
                    TotalAssists: kvp.Value.Count,
                    PointsCreated: kvp.Value.Pts,
                    ThreePtAssists: kvp.Value.Threes,
                    RimAssists: kvp.Value.Rims))
                .ToList();

        return new AssistWebDto(
            AwayAssistedMakes: awayAstMakes,
            AwayTotalMakes: awayMakes,
            HomeAssistedMakes: homeAstMakes,
            HomeTotalMakes: homeMakes,
            AwayAssistedPts: awayAstPts,
            HomeAssistedPts: homeAstPts,
            AwayDuos: TopDuosFor(awayAbbr),
            HomeDuos: TopDuosFor(homeAbbr),
            AwayPassers: TopPassersFor(awayAbbr),
            HomePassers: TopPassersFor(homeAbbr),
            Shots: shots);
    }
}
