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
    [GeneratedRegex(@"^(?:SUB:\s*(?<in>.+?)\s+FOR\s+(?<out>.+)|(?<in>.+?)\s+enters the game for\s+(?<out>.+?)\.?)$", RegexOptions.IgnoreCase)]
    private static partial Regex SubRegex();

    [GeneratedRegex(@"\(([^()]+?)(?:\s+\d+\s+AST|\s+assists)\)", RegexOptions.IgnoreCase)]
    private static partial Regex AssistRegex();

    private static bool IsMadeFieldGoal(GameDnaPbpInput ev) =>
        (ev.IsFieldGoal && string.Equals(ev.ShotResult, "Made", StringComparison.OrdinalIgnoreCase))
        || string.Equals(ev.ActionType, "Made Shot", StringComparison.OrdinalIgnoreCase);

    private static bool IsMissedFieldGoal(GameDnaPbpInput ev) =>
        (ev.IsFieldGoal && string.Equals(ev.ShotResult, "Missed", StringComparison.OrdinalIgnoreCase))
        || string.Equals(ev.ActionType, "Missed Shot", StringComparison.OrdinalIgnoreCase);

    private static bool IsMadeFreeThrow(GameDnaPbpInput ev) =>
        string.Equals(ev.ActionType, "Free Throw", StringComparison.OrdinalIgnoreCase)
        && (string.Equals(ev.ShotResult, "Made", StringComparison.OrdinalIgnoreCase)
            || (string.IsNullOrWhiteSpace(ev.ShotResult)
                && !ev.Description.StartsWith("MISS", StringComparison.OrdinalIgnoreCase)
                && !ev.Description.Contains("misses", StringComparison.OrdinalIgnoreCase)));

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
        var fourFactors = BuildFourFactors(ordered, awayAbbr, homeAbbr, gameLogs);

        return new GameDnaDto(
            GameId: gameId,
            AwayTeam: awayAbbr,
            HomeTeam: homeAbbr,
            AwayScore: awayFinal,
            HomeScore: homeFinal,
            ScoreFlow: scoreFlow,
            Rotations: rotations,
            ProcessLuck: processLuck,
            AssistWeb: assistWeb,
            FourFactors: fourFactors);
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
                if (IsMadeFieldGoal(next))
                {
                    return (pts, $"ATO: +{pts} PTS");
                }
                continue;
            }

            if (!isSameTeam && (next.IsFieldGoal || string.Equals(next.ActionType, "Turnover", StringComparison.OrdinalIgnoreCase)))
            {
                break;
            }

            if (isSameTeam && (IsMissedFieldGoal(next)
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
        var (awayRows, awaySummary) = BuildTeamRotationRows(ordered, awayAbbr, isHomeTeam: false, gameLogs, maxPeriod);
        var (homeRows, homeSummary) = BuildTeamRotationRows(ordered, homeAbbr, isHomeTeam: true, gameLogs, maxPeriod);

        return new RotationGanttDto(totalGameSec, maxPeriod, awayRows, homeRows, awaySummary, homeSummary);
    }

    private sealed class PlayerIdentity
    {
        public required string Key { get; init; }
        public required string DisplayName { get; set; }
        public string? BoxLastName { get; set; }
        public double? BoxMinutes { get; set; }
        public int? BoxPlusMinus { get; set; }
        public int? BoxPts { get; set; }
        public int? BoxPf { get; set; }
    }

    private sealed class ActiveStintTracker
    {
        public double StartSec { get; init; }
        public string StartClock { get; init; } = "12:00";
        public int StartTeam { get; init; }
        public int StartOpp { get; init; }
        public int PlayerPts { get; set; }
        public int PlayerFgm { get; set; }
        public int PlayerFga { get; set; }
        public int PlayerFg3m { get; set; }
        public int PlayerFg3a { get; set; }
        public int PlayerAst { get; set; }
        public int PlayerPf { get; set; }
    }

    private sealed class LineupAccum
    {
        public required string[] Keys { get; init; }
        public double TotalSec { get; set; }
        public int TeamPts { get; set; }
        public int OppPts { get; set; }
        public List<LineupWindowDto> Windows { get; } = [];
    }

    private static (IReadOnlyList<PlayerRotationRowDto> Rows, TeamRotationSummaryDto Summary) BuildTeamRotationRows(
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
                BoxPlusMinus = log.PlusMinus,
                BoxPts = log.Pts,
                BoxPf = log.Pf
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
        var foulPinsByPlayer = new Dictionary<string, List<StintFoulPinDto>>(StringComparer.OrdinalIgnoreCase);
        var lineupMap = new Dictionary<string, LineupAccum>(StringComparer.Ordinal);
        string? closingLineupSig = null;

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
                        var isEspnSub = ev.Description.Contains("enters the game for", StringComparison.OrdinalIgnoreCase);
                        var inKey = ResolvePlayerKey(isEspnSub ? ev.PlayerId : null, m.Groups["in"].Value);
                        var outKey = ResolvePlayerKey(isEspnSub ? null : ev.PlayerId, m.Groups["out"].Value);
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

            // Pass 2: simulate stints + per-stint stats + foul pins + 5-man lineup windows
            var active = new Dictionary<string, ActiveStintTracker>(StringComparer.OrdinalIgnoreCase);
            var initTeamScore = isHomeTeam ? prevPeriodHome : prevPeriodAway;
            var initOppScore = isHomeTeam ? prevPeriodAway : prevPeriodHome;
            var periodStartClock = period <= 4 ? "12:00" : "05:00";

            foreach (var s in starters)
            {
                active[s] = new ActiveStintTracker
                {
                    StartSec = pStart,
                    StartClock = periodStartClock,
                    StartTeam = initTeamScore,
                    StartOpp = initOppScore
                };
            }

            var lineupWinStart = pStart;
            var lineupStartTeam = initTeamScore;
            var lineupStartOpp = initOppScore;

            void RecordLineupWindow(double winEnd, int curTeamScore, int curOppScore, bool isFinalClose = false)
            {
                if (active.Count is < 4 or > 6) return;
                var keys = active.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).Take(5).ToArray();
                var sig = string.Join("|", keys);
                if (isFinalClose) closingLineupSig = sig;

                var dt = winEnd - lineupWinStart;
                if (dt < 1.0) return;

                if (!lineupMap.TryGetValue(sig, out var acc))
                {
                    acc = new LineupAccum { Keys = keys };
                    lineupMap[sig] = acc;
                }

                acc.TotalSec += dt;
                acc.TeamPts += Math.Max(0, curTeamScore - lineupStartTeam);
                acc.OppPts += Math.Max(0, curOppScore - lineupStartOpp);
                acc.Windows.Add(new LineupWindowDto(lineupWinStart, winEnd, period));
            }

            var endHome = prevPeriodHome;
            var endAway = prevPeriodAway;

            foreach (var ev in periodEvents)
            {
                endHome = ev.ScoreHome;
                endAway = ev.ScoreAway;

                if (!string.Equals(ev.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase)) continue;

                var elapsed = Math.Clamp(ComputeElapsedSeconds(ev.Period, ev.SecondsRemaining, ev.Clock), pStart, pEnd);
                var clk = PlayByPlayPlayMatcher.FormatClock(ev.Clock);
                var curTeam = isHomeTeam ? ev.ScoreHome : ev.ScoreAway;
                var curOpp = isHomeTeam ? ev.ScoreAway : ev.ScoreHome;

                if (string.Equals(ev.ActionType, "Substitution", StringComparison.OrdinalIgnoreCase))
                {
                    var m = SubRegex().Match(ev.Description);
                    if (!m.Success) continue;

                    RecordLineupWindow(elapsed, curTeam, curOpp);

                    var isEspnSub = ev.Description.Contains("enters the game for", StringComparison.OrdinalIgnoreCase);
                    var inKey = ResolvePlayerKey(isEspnSub ? ev.PlayerId : null, m.Groups["in"].Value);
                    var outKey = ResolvePlayerKey(isEspnSub ? null : ev.PlayerId, m.Groups["out"].Value);

                    if (active.TryGetValue(outKey, out var outStint))
                    {
                        if (elapsed > outStint.StartSec + 0.5)
                        {
                            var teamPts = Math.Max(0, curTeam - outStint.StartTeam);
                            var oppPts = Math.Max(0, curOpp - outStint.StartOpp);
                            AddStint(stintsByPlayer, outKey, new PlayerStintDto(
                                outStint.StartSec, elapsed, period, teamPts - oppPts,
                                outStint.StartClock, clk, teamPts, oppPts,
                                outStint.PlayerPts, outStint.PlayerFgm, outStint.PlayerFga,
                                outStint.PlayerFg3m, outStint.PlayerFg3a, outStint.PlayerAst, outStint.PlayerPf));
                        }
                        active.Remove(outKey);
                    }

                    if (!active.ContainsKey(inKey))
                    {
                        active[inKey] = new ActiveStintTracker
                        {
                            StartSec = elapsed,
                            StartClock = clk,
                            StartTeam = curTeam,
                            StartOpp = curOpp
                        };
                    }

                    lineupWinStart = elapsed;
                    lineupStartTeam = curTeam;
                    lineupStartOpp = curOpp;
                    continue;
                }

                // Attribute field goals, free throws, fouls, and assists to active stints
                var actorKey = ev.PlayerId.HasValue && ev.PlayerId.Value > 0
                    ? ResolvePlayerKey(ev.PlayerId, ev.PlayerName)
                    : null;

                if (ev.IsFieldGoal && actorKey is not null && active.TryGetValue(actorKey, out var shooterStint))
                {
                    var isThree = PbpSpatialEngine.IsThreePoint(ev.Description, ev.ActionType);
                    var made = string.Equals(ev.ShotResult, "Made", StringComparison.OrdinalIgnoreCase);
                    shooterStint.PlayerFga++;
                    if (isThree) shooterStint.PlayerFg3a++;
                    if (made)
                    {
                        shooterStint.PlayerFgm++;
                        if (isThree) shooterStint.PlayerFg3m++;
                        shooterStint.PlayerPts += isThree ? 3 : 2;
                    }

                    if (made)
                    {
                        var astMatch = AssistRegex().Match(ev.Description);
                        if (astMatch.Success)
                        {
                            var passerKey = ResolvePlayerKey(null, astMatch.Groups[1].Value);
                            if (active.TryGetValue(passerKey, out var passerStint))
                            {
                                passerStint.PlayerAst++;
                            }
                        }
                    }
                }
                else if (IsMadeFreeThrow(ev)
                         && actorKey is not null
                         && active.TryGetValue(actorKey, out var ftStint))
                {
                    ftStint.PlayerPts += 1;
                }
                else if (string.Equals(ev.ActionType, "Foul", StringComparison.OrdinalIgnoreCase)
                         && actorKey is not null
                         && !ev.Description.Contains("TECH", StringComparison.OrdinalIgnoreCase))
                {
                    if (active.TryGetValue(actorKey, out var foulStint))
                    {
                        foulStint.PlayerPf++;
                    }

                    if (!foulPinsByPlayer.TryGetValue(actorKey, out var pins))
                    {
                        pins = [];
                        foulPinsByPlayer[actorKey] = pins;
                    }
                    var foulNum = pins.Count + 1;
                    var isTrouble = (period <= 2 && foulNum >= 3) || foulNum >= 4;
                    pins.Add(new StintFoulPinDto(elapsed, period, clk, foulNum, isTrouble));
                }
            }

            // Close all remaining stints & lineup window at period end
            var endTeam = isHomeTeam ? endHome : endAway;
            var endOpp = isHomeTeam ? endAway : endHome;
            RecordLineupWindow(pEnd, endTeam, endOpp, isFinalClose: period == maxPeriod);

            foreach (var (pKey, st) in active)
            {
                if (pEnd > st.StartSec + 0.5)
                {
                    var teamPts = Math.Max(0, endTeam - st.StartTeam);
                    var oppPts = Math.Max(0, endOpp - st.StartOpp);
                    AddStint(stintsByPlayer, pKey, new PlayerStintDto(
                        st.StartSec, pEnd, period, teamPts - oppPts,
                        st.StartClock, "00:00", teamPts, oppPts,
                        st.PlayerPts, st.PlayerFgm, st.PlayerFga,
                        st.PlayerFg3m, st.PlayerFg3a, st.PlayerAst, st.PlayerPf));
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
        string? gasTankPlayer = null;
        double gasTankMinutes = 0.0;

        foreach (var (pKey, stints) in stintsByPlayer)
        {
            if (pKey.StartsWith("unknown:", StringComparison.Ordinal)) continue;
            var identity = registry.GetValueOrDefault(pKey);
            var pbpMinutes = Math.Round(stints.Sum(s => s.EndElapsedSec - s.StartElapsedSec) / 60.0, 1);
            var totalMin = identity?.BoxMinutes ?? pbpMinutes;
            if (totalMin < 1.0 && pbpMinutes < 1.0) continue;

            var longest = ComputeLongestContinuousMinutes(stints);
            var displayName = identity?.DisplayName ?? pKey;
            if (longest > gasTankMinutes)
            {
                gasTankMinutes = longest;
                gasTankPlayer = displayName;
            }

            var gamePm = identity?.BoxPlusMinus ?? stints.Sum(s => s.PlusMinus);
            var pts = identity?.BoxPts ?? stints.Sum(s => s.PlayerPts);
            var pins = foulPinsByPlayer.GetValueOrDefault(pKey) ?? [];
            var fouls = identity?.BoxPf ?? pins.Count;

            rows.Add(new PlayerRotationRowDto(
                PlayerKey: pKey,
                DisplayName: displayName,
                TeamAbbreviation: teamAbbr,
                TotalMinutes: totalMin,
                GamePlusMinus: gamePm,
                IsCloser: closers.Contains(pKey),
                IsStarter: q1Starters.Contains(pKey),
                Points: pts,
                Fouls: fouls,
                LongestStintMinutes: longest,
                Stints: stints,
                FoulPins: pins));
        }

        var orderedRows = rows
            .OrderByDescending(r => r.TotalMinutes)
            .ThenByDescending(r => r.IsStarter)
            .Take(11)
            .ToList();

        var starterRows = orderedRows.Where(r => r.IsStarter).ToList();
        var benchRows = orderedRows.Where(r => !r.IsStarter).ToList();
        var startersPts = starterRows.Sum(r => r.Points);
        var benchPts = benchRows.Sum(r => r.Points);
        var startersPm = starterRows.Count > 0 ? (int)Math.Round(starterRows.Average(r => r.GamePlusMinus)) : 0;
        var benchPm = benchRows.Count > 0 ? (int)Math.Round(benchRows.Average(r => r.GamePlusMinus)) : 0;

        var keyUnits = BuildKeyLineupUnits(lineupMap, registry, closingLineupSig);
        var summary = new TeamRotationSummaryDto(
            StartersPts: startersPts,
            BenchPts: benchPts,
            StartersPlusMinus: startersPm,
            BenchPlusMinus: benchPm,
            GasTankPlayer: gasTankPlayer,
            GasTankMinutes: gasTankMinutes,
            KeyUnits: keyUnits);

        return (orderedRows, summary);
    }

    private static double ComputeLongestContinuousMinutes(List<PlayerStintDto> stints)
    {
        if (stints.Count == 0) return 0.0;
        var best = 0.0;
        var curStart = stints[0].StartElapsedSec;
        var curEnd = stints[0].EndElapsedSec;

        for (var i = 1; i < stints.Count; i++)
        {
            if (stints[i].StartElapsedSec - curEnd <= 2.0)
            {
                curEnd = Math.Max(curEnd, stints[i].EndElapsedSec);
            }
            else
            {
                best = Math.Max(best, curEnd - curStart);
                curStart = stints[i].StartElapsedSec;
                curEnd = stints[i].EndElapsedSec;
            }
        }

        best = Math.Max(best, curEnd - curStart);
        return Math.Round(best / 60.0, 1);
    }

    private static IReadOnlyList<LineupUnitDto> BuildKeyLineupUnits(
        Dictionary<string, LineupAccum> lineupMap,
        Dictionary<string, PlayerIdentity> registry,
        string? closingSig)
    {
        if (lineupMap.Count == 0) return [];

        LineupUnitDto ToUnit(string label, LineupAccum acc) => new(
            Label: label,
            PlayerKeys: acc.Keys,
            PlayerNames: acc.Keys.Select(k => ExtractLastNameDisplay(registry.GetValueOrDefault(k)?.DisplayName ?? k)).ToList(),
            TotalMinutes: Math.Round(acc.TotalSec / 60.0, 1),
            PlusMinus: acc.TeamPts - acc.OppPts,
            TeamPts: acc.TeamPts,
            OppPts: acc.OppPts,
            Windows: acc.Windows);

        var units = new List<LineupUnitDto>();
        var usedSigs = new HashSet<string>(StringComparer.Ordinal);

        var qualified = lineupMap
            .Where(kvp => kvp.Value.TotalSec >= 90.0)
            .ToList();

        var best = (qualified.Count > 0 ? qualified : [.. lineupMap])
            .OrderByDescending(kvp => kvp.Value.TeamPts - kvp.Value.OppPts)
            .ThenByDescending(kvp => kvp.Value.TotalSec)
            .FirstOrDefault();
        if (best.Key is not null)
        {
            units.Add(ToUnit("Best Unit", best.Value));
            usedSigs.Add(best.Key);
        }

        var worst = (qualified.Count > 0 ? qualified : [.. lineupMap])
            .OrderBy(kvp => kvp.Value.TeamPts - kvp.Value.OppPts)
            .ThenByDescending(kvp => kvp.Value.TotalSec)
            .FirstOrDefault();
        if (worst.Key is not null && usedSigs.Add(worst.Key))
        {
            units.Add(ToUnit("Worst Unit", worst.Value));
        }

        var mostUsed = lineupMap
            .OrderByDescending(kvp => kvp.Value.TotalSec)
            .FirstOrDefault(kvp => !usedSigs.Contains(kvp.Key));
        if (mostUsed.Key is not null && usedSigs.Add(mostUsed.Key))
        {
            units.Add(ToUnit("Most Used", mostUsed.Value));
        }

        if (!string.IsNullOrWhiteSpace(closingSig)
            && lineupMap.TryGetValue(closingSig, out var closingAcc)
            && usedSigs.Add(closingSig))
        {
            units.Add(ToUnit("Closing 5", closingAcc));
        }

        return units;
    }

    private static string ExtractLastNameDisplay(string fullName)
    {
        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return fullName;
        if (parts.Length >= 2 && parts[^1] is "Jr." or "Sr." or "II" or "III" or "IV")
        {
            return $"{parts[^2]} {parts[^1]}";
        }
        return parts[^1];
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
            var isThree = PbpSpatialEngine.IsThreePoint(ev.Description, ev.ActionType);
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
                ? PbpSpatialEngine.ClassifyZone(ev.XLegacy.Value, ev.YLegacy.Value, ev.Description, ev.ActionType)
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
        var receivers = new Dictionary<(string Team, string Scorer), (int Count, int Pts, int Threes, int Rims)>();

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
            var isThree = PbpSpatialEngine.IsThreePoint(ev.Description, ev.ActionType);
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

            var zoneId = PbpSpatialEngine.ClassifyZone(x, y, ev.Description, ev.ActionType);
            var zoneLabel = CourtZoneId.All.FirstOrDefault(z => z.Id == zoneId).Label ?? zoneId;
            var clockDisp = PlayByPlayPlayMatcher.FormatClock(ev.Clock);
            var creationType = ClassifyAssistCreation(ev.Description, ev.SubType, isThree);

            shots.Add(new AssistedShotPointDto(
                team, passer, scorer, x, y, isThree, ev.Period, clockDisp, zoneLabel, pts, creationType, ev.IsClutch));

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

            var rKey = (team.ToUpperInvariant(), scorer);
            var rCur = receivers.GetValueOrDefault(rKey);
            receivers[rKey] = (
                rCur.Count + 1,
                rCur.Pts + pts,
                rCur.Threes + (isThree ? 1 : 0),
                rCur.Rims + (isRim ? 1 : 0));
        }

        IReadOnlyList<AssistDuoDto> TopDuosFor(string abbr) =>
            duos
                .Where(kvp => string.Equals(kvp.Key.Team, abbr, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(kvp => kvp.Value.Count)
                .ThenByDescending(kvp => kvp.Value.Pts)
                .Take(5)
                .Select(kvp =>
                {
                    var pLast = ExtractLastName(kvp.Key.Passer);
                    var sLast = ExtractLastName(kvp.Key.Scorer);
                    var recip = duos
                        .Where(other =>
                            string.Equals(other.Key.Team, abbr, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(ExtractLastName(other.Key.Passer), sLast, StringComparison.Ordinal)
                            && string.Equals(ExtractLastName(other.Key.Scorer), pLast, StringComparison.Ordinal))
                        .Sum(other => other.Value.Count);
                    return new AssistDuoDto(
                        TeamAbbreviation: abbr,
                        PasserName: kvp.Key.Passer,
                        ScorerName: kvp.Key.Scorer,
                        Count: kvp.Value.Count,
                        ThreePtCount: kvp.Value.Threes,
                        RimCount: kvp.Value.Rims,
                        MidPaintCount: kvp.Value.MidPaint,
                        PointsCreated: kvp.Value.Pts,
                        AvgX: Math.Round(kvp.Value.SumX / kvp.Value.Count, 1),
                        AvgY: Math.Round(kvp.Value.SumY / kvp.Value.Count, 1),
                        ReciprocalCount: recip);
                })
                .ToList();

        IReadOnlyList<PasserSummaryDto> TopPassersFor(string abbr) =>
            passers
                .Where(kvp => string.Equals(kvp.Key.Team, abbr, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(kvp => kvp.Value.Count)
                .ThenByDescending(kvp => kvp.Value.Pts)
                .Take(5)
                .Select(kvp =>
                {
                    var targets = duos
                        .Where(d => string.Equals(d.Key.Team, abbr, StringComparison.OrdinalIgnoreCase)
                                    && string.Equals(d.Key.Passer, kvp.Key.Passer, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(d => d.Value.Count)
                        .Take(2)
                        .Select(d => $"{ExtractLastNameDisplay(d.Key.Scorer)} ({d.Value.Count})");
                    var summary = string.Join(", ", targets);
                    return new PasserSummaryDto(
                        TeamAbbreviation: abbr,
                        PasserName: kvp.Key.Passer,
                        TotalAssists: kvp.Value.Count,
                        PointsCreated: kvp.Value.Pts,
                        ThreePtAssists: kvp.Value.Threes,
                        RimAssists: kvp.Value.Rims,
                        TopTargetsSummary: string.IsNullOrEmpty(summary) ? null : $"→ {summary}");
                })
                .ToList();

        IReadOnlyList<ReceiverSummaryDto> TopReceiversFor(string abbr) =>
            receivers
                .Where(kvp => string.Equals(kvp.Key.Team, abbr, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(kvp => kvp.Value.Count)
                .ThenByDescending(kvp => kvp.Value.Pts)
                .Take(5)
                .Select(kvp =>
                {
                    var feeders = duos
                        .Where(d => string.Equals(d.Key.Team, abbr, StringComparison.OrdinalIgnoreCase)
                                    && string.Equals(d.Key.Scorer, kvp.Key.Scorer, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(d => d.Value.Count)
                        .Take(2)
                        .Select(d => $"{ExtractLastNameDisplay(d.Key.Passer)} ({d.Value.Count})");
                    var summary = string.Join(", ", feeders);
                    return new ReceiverSummaryDto(
                        TeamAbbreviation: abbr,
                        ScorerName: kvp.Key.Scorer,
                        AssistedMakes: kvp.Value.Count,
                        AssistedPoints: kvp.Value.Pts,
                        ThreePtMakes: kvp.Value.Threes,
                        RimMakes: kvp.Value.Rims,
                        TopFeedersSummary: string.IsNullOrEmpty(summary) ? null : $"← {summary}");
                })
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
            AwayReceivers: TopReceiversFor(awayAbbr),
            HomeReceivers: TopReceiversFor(homeAbbr),
            Shots: shots);
    }

    public static string ClassifyAssistCreation(string description, string? subType, bool isThree)
    {
        var text = $"{subType} {description}";
        if (text.Contains("Alley Oop", StringComparison.OrdinalIgnoreCase)) return "Lob";
        if (text.Contains("Cutting", StringComparison.OrdinalIgnoreCase)) return "Cut";
        if (text.Contains("Fast Break", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Running", StringComparison.OrdinalIgnoreCase)) return "Transition";
        if (isThree) return "3PT";
        return "Other";
    }

    // =========================================================================
    // 5. Four Factors & Possession Levers
    // =========================================================================

    private static FourFactorsSummaryDto BuildFourFactors(
        List<GameDnaPbpInput> ordered,
        string awayAbbr,
        string homeAbbr,
        IReadOnlyList<PlayerGameLogDto> gameLogs)
    {
        var awayLogs = gameLogs.Where(l => string.Equals(l.TeamAbbreviation, awayAbbr, StringComparison.OrdinalIgnoreCase)).ToList();
        var homeLogs = gameLogs.Where(l => string.Equals(l.TeamAbbreviation, homeAbbr, StringComparison.OrdinalIgnoreCase)).ToList();

        var (awayPaint, away2nd, awayFb, awayPot) = ComputePossessionLevers(ordered, awayAbbr);
        var (homePaint, home2nd, homeFb, homePot) = ComputePossessionLevers(ordered, homeAbbr);

        var away = BuildTeamFourFactors(awayAbbr, awayLogs, homeLogs, ordered, awayPaint, away2nd, awayFb, awayPot);
        var home = BuildTeamFourFactors(homeAbbr, homeLogs, awayLogs, ordered, homePaint, home2nd, homeFb, homePot);

        var edges = new List<(double Score, string Text)>
        {
            (Math.Abs(away.EfgPct - home.EfgPct) * 1.2, $"{(away.EfgPct >= home.EfgPct ? awayAbbr : homeAbbr)} eFG% ({Math.Max(away.EfgPct, home.EfgPct):0.0}% vs {Math.Min(away.EfgPct, home.EfgPct):0.0}%)"),
            (Math.Abs(away.TovPct - home.TovPct) * 1.1, $"{(away.TovPct <= home.TovPct ? awayAbbr : homeAbbr)} ball security ({Math.Min(away.TovPct, home.TovPct):0.0}% TOV%)"),
            (Math.Abs(away.OrebPct - home.OrebPct) * 0.5, $"{(away.OrebPct >= home.OrebPct ? awayAbbr : homeAbbr)} glass ({Math.Max(away.OrebPct, home.OrebPct):0.0}% OREB%)"),
            (Math.Abs(away.Ftr - home.Ftr) * 0.4, $"{(away.Ftr >= home.Ftr ? awayAbbr : homeAbbr)} foul line ({Math.Max(away.Ftr, home.Ftr):0.0} FTr)")
        };

        var topEdge = edges.OrderByDescending(e => e.Score).First().Text;
        return new FourFactorsSummaryDto(away, home, $"Key Lever: {topEdge}");
    }

    private static TeamFourFactorsDto BuildTeamFourFactors(
        string teamAbbr,
        List<PlayerGameLogDto> teamLogs,
        List<PlayerGameLogDto> oppLogs,
        List<GameDnaPbpInput> ordered,
        int paintPts,
        int secondChancePts,
        int fastBreakPts,
        int potPts)
    {
        int fgm, fga, fg3m, fta, tov, oreb, oppDreb;
        if (teamLogs.Count > 0)
        {
            fgm = teamLogs.Sum(l => l.Fgm);
            fga = teamLogs.Sum(l => l.Fga);
            fg3m = teamLogs.Sum(l => l.Fg3m);
            fta = teamLogs.Sum(l => l.Fta);
            tov = teamLogs.Sum(l => l.Tov);
            oreb = teamLogs.Sum(l => l.Oreb);
            oppDreb = oppLogs.Sum(l => l.Dreb);
        }
        else
        {
            fgm = ordered.Count(e => e.IsFieldGoal && string.Equals(e.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase) && string.Equals(e.ShotResult, "Made", StringComparison.OrdinalIgnoreCase));
            fga = ordered.Count(e => e.IsFieldGoal && string.Equals(e.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase));
            fg3m = ordered.Count(e => e.IsFieldGoal && string.Equals(e.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase) && string.Equals(e.ShotResult, "Made", StringComparison.OrdinalIgnoreCase) && PbpSpatialEngine.IsThreePoint(e.Description, e.ActionType));
            fta = ordered.Count(e => string.Equals(e.ActionType, "Free Throw", StringComparison.OrdinalIgnoreCase) && string.Equals(e.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase));
            tov = ordered.Count(e => string.Equals(e.ActionType, "Turnover", StringComparison.OrdinalIgnoreCase) && string.Equals(e.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase));
            oreb = 0;
            oppDreb = 0;
        }

        var efg = fga > 0 ? Math.Round((fgm + 0.5 * fg3m) * 100.0 / fga, 1) : 0.0;
        var possDenom = fga + 0.44 * fta + tov;
        var tovPct = possDenom > 0 ? Math.Round(tov * 100.0 / possDenom, 1) : 0.0;
        var orebDenom = oreb + oppDreb;
        var orebPct = orebDenom > 0 ? Math.Round(oreb * 100.0 / orebDenom, 1) : 0.0;
        var ftr = fga > 0 ? Math.Round(fta * 100.0 / fga, 1) : 0.0;

        return new TeamFourFactorsDto(teamAbbr, efg, tovPct, orebPct, ftr, paintPts, secondChancePts, fastBreakPts, potPts);
    }

    private static (int PaintPts, int SecondChancePts, int FastBreakPts, int PotPts) ComputePossessionLevers(
        List<GameDnaPbpInput> ordered,
        string teamAbbr)
    {
        var paint = 0;
        var secondChance = 0;
        var fastBreak = 0;
        var pot = 0;

        double? orebExpiry = null;
        double? oppTovExpiry = null;
        var orebPeriod = 0;
        var oppTovPeriod = 0;
        string? lastMissedTeam = null;

        foreach (var ev in ordered)
        {
            var elapsed = ComputeElapsedSeconds(ev.Period, ev.SecondsRemaining, ev.Clock);
            var isTeam = string.Equals(ev.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase);

            if (IsMissedFieldGoal(ev))
            {
                lastMissedTeam = ev.TeamAbbreviation;
                continue;
            }

            if (string.Equals(ev.ActionType, "Rebound", StringComparison.OrdinalIgnoreCase))
            {
                if (isTeam && string.Equals(lastMissedTeam, teamAbbr, StringComparison.OrdinalIgnoreCase))
                {
                    orebExpiry = elapsed + 18.0;
                    orebPeriod = ev.Period;
                }
                else if (!isTeam && !string.IsNullOrWhiteSpace(ev.TeamAbbreviation))
                {
                    orebExpiry = null;
                    oppTovExpiry = null;
                }
                lastMissedTeam = null;
                continue;
            }

            if (string.Equals(ev.ActionType, "Turnover", StringComparison.OrdinalIgnoreCase))
            {
                if (!isTeam && !string.IsNullOrWhiteSpace(ev.TeamAbbreviation))
                {
                    oppTovExpiry = elapsed + 22.0;
                    oppTovPeriod = ev.Period;
                    orebExpiry = null;
                }
                else if (isTeam)
                {
                    orebExpiry = null;
                    oppTovExpiry = null;
                }
                lastMissedTeam = null;
                continue;
            }

            if (ev.IsFieldGoal && isTeam && string.Equals(ev.ShotResult, "Made", StringComparison.OrdinalIgnoreCase))
            {
                var isThree = PbpSpatialEngine.IsThreePoint(ev.Description, ev.ActionType);
                var pts = isThree ? 3 : 2;

                if (!isThree && ev.XLegacy.HasValue && ev.YLegacy.HasValue)
                {
                    var zone = PbpSpatialEngine.ClassifyZone(ev.XLegacy.Value, ev.YLegacy.Value, ev.Description, ev.ActionType);
                    if (zone is CourtZoneId.Rim or CourtZoneId.Paint)
                    {
                        paint += 2;
                    }
                }

                if (ev.Description.Contains("Fast Break", StringComparison.OrdinalIgnoreCase)
                    || ev.Description.Contains("Running", StringComparison.OrdinalIgnoreCase))
                {
                    fastBreak += pts;
                }

                if (orebExpiry.HasValue && ev.Period == orebPeriod && elapsed <= orebExpiry.Value)
                {
                    secondChance += pts;
                    orebExpiry = null;
                }

                if (oppTovExpiry.HasValue && ev.Period == oppTovPeriod && elapsed <= oppTovExpiry.Value)
                {
                    pot += pts;
                    oppTovExpiry = null;
                }

                lastMissedTeam = null;
                continue;
            }

            if (IsMadeFreeThrow(ev) && isTeam)
            {
                if (orebExpiry.HasValue && ev.Period == orebPeriod && elapsed <= orebExpiry.Value)
                {
                    secondChance += 1;
                }
                if (oppTovExpiry.HasValue && ev.Period == oppTovPeriod && elapsed <= oppTovExpiry.Value)
                {
                    pot += 1;
                }
            }
        }

        return (paint, secondChance, fastBreak, pot);
    }
}
