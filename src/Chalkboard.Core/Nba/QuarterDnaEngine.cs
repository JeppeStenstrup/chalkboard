namespace Chalkboard.Core.Nba;

public sealed record GamePeriodScoreInput(
    string GameId,
    string HomeTeam,
    string AwayTeam,
    int Period,
    int ScoreHome,
    int ScoreAway);

public sealed record QuarterSplitDto(
    int Quarter,
    string Label,
    double AvgMargin,
    int Rank,
    double AvgPointsFor,
    double AvgPointsAgainst);

public sealed record TeamQuarterDnaDto(
    string TeamAbbreviation,
    int GamesAnalyzed,
    IReadOnlyList<QuarterSplitDto> Quarters,
    int GamesWith10PtLead,
    int Blown10PtLeads,
    int ComebacksFrom10Down,
    string IdentityTag,
    QuarterSplitDto BestQuarter,
    QuarterSplitDto WorstQuarter);

public sealed record QuarterWavePointDto(
    int Quarter,
    string Label,
    double FavoriteAvgMargin,
    double OpponentAvgMargin,
    double NetSwing);

public sealed record MatchupQuarterWaveDto(
    TeamQuarterDnaDto Favorite,
    TeamQuarterDnaDto Opponent,
    IReadOnlyList<QuarterWavePointDto> Points,
    string KeySwingSummary);

/// <summary>
/// Computes quarter-by-quarter team scoring DNA (Q1-Q4 margins, league ranks, blown 10+ leads, comebacks).
/// </summary>
public static class QuarterDnaEngine
{
    public static IReadOnlyDictionary<string, TeamQuarterDnaDto> BuildLeagueQuarterDna(
        IReadOnlyList<GamePeriodScoreInput> periodEnds,
        IReadOnlyDictionary<string, (int HomeScore, int AwayScore)> finalScores)
    {
        if (periodEnds.Count == 0)
        {
            return new Dictionary<string, TeamQuarterDnaDto>(StringComparer.OrdinalIgnoreCase);
        }

        var teamGames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var teamLead10 = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var teamBlown10 = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var teamComeback10 = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // (team, quarter) -> (sumFor, sumAgainst, count)
        var qAccum = new Dictionary<(string Team, int Q), (int For, int Against, int Count)>();

        foreach (var gameGroup in periodEnds.GroupBy(p => p.GameId, StringComparer.OrdinalIgnoreCase))
        {
            var ordered = gameGroup.OrderBy(p => p.Period).ToList();
            if (ordered.Count == 0)
            {
                continue;
            }

            var first = ordered[0];
            if (string.IsNullOrWhiteSpace(first.HomeTeam) || string.IsNullOrWhiteSpace(first.AwayTeam))
            {
                continue;
            }

            var home = first.HomeTeam.Trim().ToUpperInvariant();
            var away = first.AwayTeam.Trim().ToUpperInvariant();

            teamGames[home] = teamGames.GetValueOrDefault(home) + 1;
            teamGames[away] = teamGames.GetValueOrDefault(away) + 1;

            var prevHome = 0;
            var prevAway = 0;
            var homeLed10 = false;
            var awayLed10 = false;

            foreach (var p in ordered)
            {
                if (p.Period is < 1 or > 4)
                {
                    continue;
                }

                var hPts = Math.Max(0, p.ScoreHome - prevHome);
                var aPts = Math.Max(0, p.ScoreAway - prevAway);
                prevHome = p.ScoreHome;
                prevAway = p.ScoreAway;

                AddQuarter(qAccum, home, p.Period, hPts, aPts);
                AddQuarter(qAccum, away, p.Period, aPts, hPts);

                if (p.Period <= 3)
                {
                    var margin = p.ScoreHome - p.ScoreAway;
                    if (margin >= 10) homeLed10 = true;
                    if (margin <= -10) awayLed10 = true;
                }
            }

            var (finalHome, finalAway) = finalScores.TryGetValue(gameGroup.Key, out var fs)
                ? fs
                : (prevHome, prevAway);

            var homeWon = finalHome > finalAway;
            var awayWon = finalAway > finalHome;

            if (homeLed10)
            {
                teamLead10[home] = teamLead10.GetValueOrDefault(home) + 1;
                if (awayWon)
                {
                    teamBlown10[home] = teamBlown10.GetValueOrDefault(home) + 1;
                    teamComeback10[away] = teamComeback10.GetValueOrDefault(away) + 1;
                }
            }

            if (awayLed10)
            {
                teamLead10[away] = teamLead10.GetValueOrDefault(away) + 1;
                if (homeWon)
                {
                    teamBlown10[away] = teamBlown10.GetValueOrDefault(away) + 1;
                    teamComeback10[home] = teamComeback10.GetValueOrDefault(home) + 1;
                }
            }
        }

        var teams = teamGames.Keys.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList();
        var qRanks = new Dictionary<(string Team, int Q), int>();

        for (var q = 1; q <= 4; q++)
        {
            var ranked = teams
                .Select(t =>
                {
                    var acc = qAccum.GetValueOrDefault((t, q));
                    var margin = acc.Count > 0 ? (double)(acc.For - acc.Against) / acc.Count : double.MinValue;
                    return (Team: t, Margin: margin);
                })
                .OrderByDescending(x => x.Margin)
                .ToList();

            for (var i = 0; i < ranked.Count; i++)
            {
                qRanks[(ranked[i].Team, q)] = i + 1;
            }
        }

        var result = new Dictionary<string, TeamQuarterDnaDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var team in teams)
        {
            var splits = new List<QuarterSplitDto>(4);
            for (var q = 1; q <= 4; q++)
            {
                var acc = qAccum.GetValueOrDefault((team, q));
                var avgFor = acc.Count > 0 ? Math.Round((double)acc.For / acc.Count, 1) : 0.0;
                var avgAgainst = acc.Count > 0 ? Math.Round((double)acc.Against / acc.Count, 1) : 0.0;
                var avgMargin = acc.Count > 0 ? Math.Round((double)(acc.For - acc.Against) / acc.Count, 1) : 0.0;

                splits.Add(new QuarterSplitDto(
                    Quarter: q,
                    Label: $"Q{q}",
                    AvgMargin: avgMargin,
                    Rank: qRanks.GetValueOrDefault((team, q), teams.Count),
                    AvgPointsFor: avgFor,
                    AvgPointsAgainst: avgAgainst));
            }

            var best = splits.OrderByDescending(s => s.AvgMargin).First();
            var worst = splits.OrderBy(s => s.AvgMargin).First();
            var identity = BuildIdentityTag(best, worst);

            result[team] = new TeamQuarterDnaDto(
                TeamAbbreviation: team,
                GamesAnalyzed: teamGames[team],
                Quarters: splits,
                GamesWith10PtLead: teamLead10.GetValueOrDefault(team),
                Blown10PtLeads: teamBlown10.GetValueOrDefault(team),
                ComebacksFrom10Down: teamComeback10.GetValueOrDefault(team),
                IdentityTag: identity,
                BestQuarter: best,
                WorstQuarter: worst);
        }

        return result;
    }

    public static MatchupQuarterWaveDto BuildMatchupWave(
        TeamQuarterDnaDto favorite,
        TeamQuarterDnaDto opponent)
    {
        var points = new List<QuarterWavePointDto>(4);
        for (var q = 1; q <= 4; q++)
        {
            var favQ = favorite.Quarters.FirstOrDefault(x => x.Quarter == q);
            var oppQ = opponent.Quarters.FirstOrDefault(x => x.Quarter == q);
            var favMargin = favQ?.AvgMargin ?? 0.0;
            var oppMargin = oppQ?.AvgMargin ?? 0.0;
            var netSwing = Math.Round(favMargin - oppMargin, 1);

            points.Add(new QuarterWavePointDto(
                Quarter: q,
                Label: $"Q{q}",
                FavoriteAvgMargin: favMargin,
                OpponentAvgMargin: oppMargin,
                NetSwing: netSwing));
        }

        var biggestSwing = points.OrderByDescending(p => Math.Abs(p.NetSwing)).First();
        var leader = biggestSwing.NetSwing >= 0 ? favorite.TeamAbbreviation : opponent.TeamAbbreviation;
        var swingSummary = $"Key Swing: {biggestSwing.Label} ({leader} +{Math.Abs(biggestSwing.NetSwing):0.0} net)";

        return new MatchupQuarterWaveDto(favorite, opponent, points, swingSummary);
    }

    private static void AddQuarter(
        Dictionary<(string Team, int Q), (int For, int Against, int Count)> qAccum,
        string team,
        int q,
        int ptsFor,
        int ptsAgainst)
    {
        var cur = qAccum.GetValueOrDefault((team, q));
        qAccum[(team, q)] = (cur.For + ptsFor, cur.Against + ptsAgainst, cur.Count + 1);
    }

    private static string BuildIdentityTag(QuarterSplitDto best, QuarterSplitDto worst)
    {
        if (Math.Abs(best.AvgMargin) < 1.5 && Math.Abs(worst.AvgMargin) < 1.5)
        {
            return "Balanced";
        }

        if (Math.Abs(best.AvgMargin) >= Math.Abs(worst.AvgMargin))
        {
            return best.Quarter switch
            {
                1 => $"Fast Starter (Q1 +{best.AvgMargin:0.0})",
                3 => $"3rd-Qtr Surge (+{best.AvgMargin:0.0})",
                4 => $"Closer (Q4 +{best.AvgMargin:0.0})",
                _ => $"Q{best.Quarter} Surge (+{best.AvgMargin:0.0})"
            };
        }

        return worst.Quarter switch
        {
            1 => $"Slow Starter (Q1 {worst.AvgMargin:0.0})",
            3 => $"3rd-Qtr Dip ({worst.AvgMargin:0.0})",
            4 => $"Late Fade (Q4 {worst.AvgMargin:0.0})",
            _ => $"Q{worst.Quarter} Dip ({worst.AvgMargin:0.0})"
        };
    }
}
