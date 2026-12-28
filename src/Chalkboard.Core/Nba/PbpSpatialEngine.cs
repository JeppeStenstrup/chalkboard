namespace Chalkboard.Core.Nba;

/// <summary>
/// Pure domain engine for 7-zone PBP spatial shot profiling, Process vs. Luck (xEFG% vs eFG%),
/// and Offense-vs-Defense Clash Court matchup projections.
/// </summary>
public static class PbpSpatialEngine
{
    public static bool IsThreePoint(string? description, string? actionType = null)
    {
        if (string.Equals(actionType, "3pt", StringComparison.OrdinalIgnoreCase))
            return true;

        if (string.IsNullOrWhiteSpace(description))
            return false;

        return description.Contains("3PT", StringComparison.OrdinalIgnoreCase)
            || description.Contains("3-PT", StringComparison.OrdinalIgnoreCase)
            || description.Contains("three point", StringComparison.OrdinalIgnoreCase);
    }

    public static string ClassifyZone(int x, int y, string description, string? actionType = null)
    {
        var isThree = IsThreePoint(description, actionType);
        if (isThree)
        {
            if (x <= -210 && y <= 95)
            {
                return CourtZoneId.LeftCorner3;
            }
            if (x >= 210 && y <= 95)
            {
                return CourtZoneId.RightCorner3;
            }
            return CourtZoneId.AboveBreak3;
        }

        var distFeet = Math.Sqrt((double)x * x + (double)y * y) / 10.0;
        if (distFeet <= 5.0)
        {
            return CourtZoneId.Rim;
        }

        if (Math.Abs(x) <= 80 && y <= 142)
        {
            return CourtZoneId.Paint;
        }

        return x < 0 ? CourtZoneId.LeftMid : CourtZoneId.RightMid;
    }

    public static LeagueSpatialSummaryDto BuildLeagueSummary(
        string season,
        IReadOnlyList<PbpShotInput> shots)
    {
        if (shots.Count == 0)
        {
            return new LeagueSpatialSummaryDto(
                season,
                0,
                new Dictionary<string, LeagueZoneBaselineDto>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, TeamSpatialProfileDto>(StringComparer.OrdinalIgnoreCase));
        }

        var leagueCounts = new Dictionary<string, (int Made, int Att)>(StringComparer.OrdinalIgnoreCase);
        var teamOff = new Dictionary<string, Dictionary<string, (int Made, int Att)>>(StringComparer.OrdinalIgnoreCase);
        var teamDef = new Dictionary<string, Dictionary<string, (int Made, int Att)>>(StringComparer.OrdinalIgnoreCase);
        var teamOffTotals = new Dictionary<string, (int Att, int Made2, int Made3)>(StringComparer.OrdinalIgnoreCase);
        var teamDefTotals = new Dictionary<string, (int Att, int Made2, int Made3)>(StringComparer.OrdinalIgnoreCase);

        foreach (var (id, _, _) in CourtZoneId.All)
        {
            leagueCounts[id] = (0, 0);
        }

        var validShots = 0;
        foreach (var s in shots)
        {
            if (string.IsNullOrWhiteSpace(s.ShootingTeam) || string.IsNullOrWhiteSpace(s.DefendingTeam))
            {
                continue;
            }

            var offTeam = s.ShootingTeam.Trim().ToUpperInvariant();
            var defTeam = s.DefendingTeam.Trim().ToUpperInvariant();
            var zoneId = ClassifyZone(s.XLegacy, s.YLegacy, s.Description, s.ActionType);
            var isThree = zoneId is CourtZoneId.LeftCorner3 or CourtZoneId.RightCorner3 or CourtZoneId.AboveBreak3;
            var madeInt = s.Made ? 1 : 0;

            validShots++;
            var lc = leagueCounts[zoneId];
            leagueCounts[zoneId] = (lc.Made + madeInt, lc.Att + 1);

            AccumulateZone(teamOff, offTeam, zoneId, madeInt);
            AccumulateZone(teamDef, defTeam, zoneId, madeInt);
            AccumulateTotal(teamOffTotals, offTeam, s.Made, isThree);
            AccumulateTotal(teamDefTotals, defTeam, s.Made, isThree);
        }

        var baselines = new Dictionary<string, LeagueZoneBaselineDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, label, pts) in CourtZoneId.All)
        {
            var (made, att) = leagueCounts[id];
            var fgPct = att > 0 ? Math.Round(made * 100.0 / att, 1) : 0.0;
            var freqPct = validShots > 0 ? Math.Round(att * 100.0 / validShots, 1) : 0.0;
            baselines[id] = new LeagueZoneBaselineDto(id, label, pts, att, made, fgPct, freqPct);
        }

        var allTeams = teamOff.Keys
            .Union(teamDef.Keys, StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Precompute league ranks per zone (OffFgRank: 1 = highest FG%; DefFgRank: 1 = lowest FG% allowed)
        var offRanks = new Dictionary<(string Team, string Zone), int>();
        var defRanks = new Dictionary<(string Team, string Zone), int>();

        foreach (var (zoneId, _, _) in CourtZoneId.All)
        {
            var offRanked = allTeams
                .Select(t =>
                {
                    var (m, a) = GetZoneTuple(teamOff, t, zoneId);
                    var pct = a > 0 ? m * 100.0 / a : 0.0;
                    return (Team: t, Att: a, Pct: pct);
                })
                .OrderByDescending(x => x.Att > 0 ? x.Pct : -1.0)
                .ToList();
            for (var i = 0; i < offRanked.Count; i++)
            {
                offRanks[(offRanked[i].Team, zoneId)] = i + 1;
            }

            var defRanked = allTeams
                .Select(t =>
                {
                    var (m, a) = GetZoneTuple(teamDef, t, zoneId);
                    var pct = a > 0 ? m * 100.0 / a : 999.0;
                    return (Team: t, Att: a, Pct: pct);
                })
                .OrderBy(x => x.Att > 0 ? x.Pct : 999.0)
                .ToList();
            for (var i = 0; i < defRanked.Count; i++)
            {
                defRanks[(defRanked[i].Team, zoneId)] = i + 1;
            }
        }

        var teamProfiles = new Dictionary<string, TeamSpatialProfileDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var team in allTeams)
        {
            var offTot = teamOffTotals.GetValueOrDefault(team);
            var defTot = teamDefTotals.GetValueOrDefault(team);
            var zones = new Dictionary<string, TeamZoneStatDto>(StringComparer.OrdinalIgnoreCase);

            double offExpectedPoints = 0;
            double defExpectedPoints = 0;

            foreach (var (zoneId, label, pts) in CourtZoneId.All)
            {
                var baseLine = baselines[zoneId];
                var (offM, offA) = GetZoneTuple(teamOff, team, zoneId);
                var (defM, defA) = GetZoneTuple(teamDef, team, zoneId);

                var offFg = offA > 0 ? Math.Round(offM * 100.0 / offA, 1) : baseLine.FgPct;
                var offFreq = offTot.Att > 0 ? Math.Round(offA * 100.0 / offTot.Att, 1) : 0.0;
                var offVsLg = Math.Round(offFg - baseLine.FgPct, 1);

                var defFg = defA > 0 ? Math.Round(defM * 100.0 / defA, 1) : baseLine.FgPct;
                var defFreq = defTot.Att > 0 ? Math.Round(defA * 100.0 / defTot.Att, 1) : 0.0;
                var defVsLg = Math.Round(defFg - baseLine.FgPct, 1);

                var ptMultiplier = pts == 3 ? 1.5 : 1.0;
                offExpectedPoints += offA * (baseLine.FgPct / 100.0) * ptMultiplier;
                defExpectedPoints += defA * (baseLine.FgPct / 100.0) * ptMultiplier;

                zones[zoneId] = new TeamZoneStatDto(
                    ZoneId: zoneId,
                    Label: label,
                    PointValue: pts,
                    OffAttempts: offA,
                    OffMade: offM,
                    OffFgPct: offFg,
                    OffFreqPct: offFreq,
                    OffFgVsLeague: offVsLg,
                    OffFgRank: offRanks.GetValueOrDefault((team, zoneId), allTeams.Count),
                    DefAttempts: defA,
                    DefMade: defM,
                    DefFgPctAllowed: defFg,
                    DefFreqAllowed: defFreq,
                    DefFgVsLeague: defVsLg,
                    DefFgRank: defRanks.GetValueOrDefault((team, zoneId), allTeams.Count));
            }

            var offActualEfg = offTot.Att > 0
                ? Math.Round((offTot.Made2 + 1.5 * offTot.Made3) * 100.0 / offTot.Att, 1)
                : 0.0;
            var offExpectedEfg = offTot.Att > 0
                ? Math.Round(offExpectedPoints * 100.0 / offTot.Att, 1)
                : 0.0;
            var offDelta = Math.Round(offActualEfg - offExpectedEfg, 1);

            var defActualEfg = defTot.Att > 0
                ? Math.Round((defTot.Made2 + 1.5 * defTot.Made3) * 100.0 / defTot.Att, 1)
                : 0.0;
            var defExpectedEfg = defTot.Att > 0
                ? Math.Round(defExpectedPoints * 100.0 / defTot.Att, 1)
                : 0.0;
            var defDelta = Math.Round(defActualEfg - defExpectedEfg, 1);

            teamProfiles[team] = new TeamSpatialProfileDto(
                TeamAbbreviation: team,
                OffTotalFga: offTot.Att,
                OffActualEfgPct: offActualEfg,
                OffExpectedEfgPct: offExpectedEfg,
                OffShotMakingDelta: offDelta,
                DefTotalFga: defTot.Att,
                DefActualEfgAllowed: defActualEfg,
                DefExpectedEfgAllowed: defExpectedEfg,
                DefLuckDelta: defDelta,
                Zones: zones);
        }

        return new LeagueSpatialSummaryDto(season, validShots, baselines, teamProfiles);
    }

    public static CourtClashDto? BuildClash(
        LeagueSpatialSummaryDto summary,
        string attackingTeam,
        string defendingTeam)
    {
        if (summary.TotalShots == 0)
        {
            return null;
        }

        var atkKey = attackingTeam.Trim().ToUpperInvariant();
        var defKey = defendingTeam.Trim().ToUpperInvariant();
        if (!summary.Teams.TryGetValue(atkKey, out var atkProfile)
            || !summary.Teams.TryGetValue(defKey, out var defProfile))
        {
            return null;
        }

        var zoneClashes = new List<ZoneClashDto>(CourtZoneId.All.Count);
        foreach (var (zoneId, label, pts) in CourtZoneId.All)
        {
            if (!summary.Baselines.TryGetValue(zoneId, out var baseline)
                || !atkProfile.Zones.TryGetValue(zoneId, out var atkZone)
                || !defProfile.Zones.TryGetValue(zoneId, out var defZone))
            {
                continue;
            }

            var projectedFg = Math.Round(
                Math.Clamp(
                    baseline.FgPct + 0.55 * (atkZone.OffFgPct - baseline.FgPct) + 0.55 * (defZone.DefFgPctAllowed - baseline.FgPct),
                    15.0,
                    85.0),
                1);
            var edgeVsLeague = Math.Round(projectedFg - baseline.FgPct, 1);
            var weightedImpact = Math.Round((edgeVsLeague / 100.0) * pts * atkZone.OffFreqPct, 2);

            var tier = edgeVsLeague switch
            {
                >= 3.0 => "StrongEdge",
                >= 1.2 => "SlightEdge",
                <= -3.0 => "StrongWall",
                <= -1.2 => "SlightWall",
                _ => "Neutral"
            };

            var sign = edgeVsLeague >= 0 ? "+" : "";
            var zoneSummary = $"{atkKey} {atkZone.OffFgPct:0.0}% (#{atkZone.OffFgRank} off) vs {defKey} {defZone.DefFgPctAllowed:0.0}% allowed (#{defZone.DefFgRank} def) → {projectedFg:0.0}% proj ({sign}{edgeVsLeague:0.0}% vs lg)";

            zoneClashes.Add(new ZoneClashDto(
                ZoneId: zoneId,
                Label: label,
                PointValue: pts,
                AttackFreqPct: atkZone.OffFreqPct,
                AttackFgPct: atkZone.OffFgPct,
                AttackFgVsLeague: atkZone.OffFgVsLeague,
                AttackRank: atkZone.OffFgRank,
                DefenseFgPctAllowed: defZone.DefFgPctAllowed,
                DefenseFgVsLeague: defZone.DefFgVsLeague,
                DefenseRank: defZone.DefFgRank,
                ProjectedFgPct: projectedFg,
                EdgeVsLeaguePct: edgeVsLeague,
                WeightedImpactPtsPer100: weightedImpact,
                Tier: tier,
                Summary: zoneSummary));
        }

        if (zoneClashes.Count == 0)
        {
            return null;
        }

        var netEdge = Math.Round(zoneClashes.Sum(z => z.WeightedImpactPtsPer100), 1);
        var biggestEdge = zoneClashes
            .Where(z => z.EdgeVsLeaguePct > 0)
            .OrderByDescending(z => z.WeightedImpactPtsPer100)
            .FirstOrDefault();
        var biggestWall = zoneClashes
            .Where(z => z.EdgeVsLeaguePct < 0)
            .OrderBy(z => z.WeightedImpactPtsPer100)
            .FirstOrDefault();

        var headline = biggestEdge is not null
            ? $"{atkKey} best angle: {biggestEdge.Label} (+{biggestEdge.EdgeVsLeaguePct:0.0}% vs lg, {biggestEdge.AttackFreqPct:0.0}% freq)"
            : biggestWall is not null
                ? $"{defKey} locks down {biggestWall.Label} ({biggestWall.EdgeVsLeaguePct:0.0}% vs lg)"
                : $"{atkKey} vs {defKey} profiles evenly across all 7 court zones";

        return new CourtClashDto(
            AttackingTeam: atkKey,
            DefendingTeam: defKey,
            NetEdgePtsPer100: netEdge,
            Zones: zoneClashes,
            BiggestEdge: biggestEdge,
            BiggestWall: biggestWall,
            Headline: headline);
    }

    public static (double Delta, string Summary) ComputeSpatialPredictionDelta(
        CourtClashDto? favoriteAttack,
        CourtClashDto? opponentAttack)
    {
        if (favoriteAttack is null || opponentAttack is null)
        {
            return (0.0, "Insufficient PBP spatial sample");
        }

        var raw = (favoriteAttack.NetEdgePtsPer100 - opponentAttack.NetEdgePtsPer100) * 0.45;
        var delta = Math.Round(Math.Clamp(raw, -3.0, 3.0), 1);

        var favEdge = favoriteAttack.BiggestEdge;
        var oppEdge = opponentAttack.BiggestEdge;
        string summary;
        if (delta >= 0.4 && favEdge is not null)
        {
            summary = $"{favoriteAttack.AttackingTeam} +{favEdge.EdgeVsLeaguePct:0.0}% at {favEdge.Label} vs {favoriteAttack.DefendingTeam} (#{favEdge.DefenseRank} def)";
        }
        else if (delta <= -0.4 && oppEdge is not null)
        {
            summary = $"{opponentAttack.AttackingTeam} +{oppEdge.EdgeVsLeaguePct:0.0}% at {oppEdge.Label} vs {opponentAttack.DefendingTeam} (#{oppEdge.DefenseRank} def)";
        }
        else
        {
            summary = $"Balanced zone profile ({favoriteAttack.AttackingTeam} {FormatSigned(favoriteAttack.NetEdgePtsPer100)} vs {opponentAttack.AttackingTeam} {FormatSigned(opponentAttack.NetEdgePtsPer100)} pts/100)";
        }

        return (delta, summary);
    }

    private static void AccumulateZone(
        Dictionary<string, Dictionary<string, (int Made, int Att)>> map,
        string team,
        string zoneId,
        int made)
    {
        if (!map.TryGetValue(team, out var zones))
        {
            zones = new Dictionary<string, (int Made, int Att)>(StringComparer.OrdinalIgnoreCase);
            map[team] = zones;
        }

        var cur = zones.GetValueOrDefault(zoneId);
        zones[zoneId] = (cur.Made + made, cur.Att + 1);
    }

    private static void AccumulateTotal(
        Dictionary<string, (int Att, int Made2, int Made3)> totals,
        string team,
        bool made,
        bool isThree)
    {
        var cur = totals.GetValueOrDefault(team);
        totals[team] = (
            cur.Att + 1,
            cur.Made2 + (made && !isThree ? 1 : 0),
            cur.Made3 + (made && isThree ? 1 : 0));
    }

    private static (int Made, int Att) GetZoneTuple(
        Dictionary<string, Dictionary<string, (int Made, int Att)>> map,
        string team,
        string zoneId)
    {
        return map.TryGetValue(team, out var zones) ? zones.GetValueOrDefault(zoneId) : (0, 0);
    }

    private static string FormatSigned(double val) => val >= 0 ? $"+{val:0.0}" : $"{val:0.0}";
}
