using Chalkboard.Core.Court;

namespace Chalkboard.Core.Nhl;

public static class NhlSpatialEngine
{
    public static NhlLeagueSpatialSummaryDto BuildLeagueSummary(string season, IReadOnlyList<NhlShotInput> shots)
    {
        var offByTeam = shots
            .GroupBy(s => s.TeamAbbreviation.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var defByTeam = shots
            .GroupBy(s => s.OpponentAbbreviation.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var allTeams = offByTeam.Keys.Union(defByTeam.Keys, StringComparer.OrdinalIgnoreCase).ToList();
        var profiles = new Dictionary<string, NhlTeamSpatialProfileDto>(StringComparer.OrdinalIgnoreCase);

        foreach (var team in allTeams)
        {
            var offShots = offByTeam.GetValueOrDefault(team) ?? [];
            var defShots = defByTeam.GetValueOrDefault(team) ?? [];

            var offSog = offShots.Count(s => s.EventType is "goal" or "shot-on-goal");
            var offGoals = offShots.Count(s => s.IsGoal);
            var offXg = Math.Round(offShots.Sum(s => NhlGameDnaEngine.EstimateShotXg(s.XCoord, s.YCoord, s.ShotType, s.SituationCode, s.EventType)), 2);
            var offShPct = offSog > 0 ? Math.Round((double)offGoals / offSog * 100.0, 1) : 0.0;
            var offXShPct = offSog > 0 ? Math.Round(offXg / offSog * 100.0, 1) : 0.0;

            var defGoals = defShots.Count(s => s.IsGoal);
            var defXg = Math.Round(defShots.Sum(s => NhlGameDnaEngine.EstimateShotXg(s.XCoord, s.YCoord, s.ShotType, s.SituationCode, s.EventType)), 2);

            profiles[team] = new NhlTeamSpatialProfileDto(
                TeamAbbreviation: team,
                OffAttempts: offShots.Count,
                OffGoals: offGoals,
                OffExpectedGoals: offXg,
                OffActualShPct: offShPct,
                OffExpectedShPct: offXShPct,
                OffFinishingDelta: Math.Round(offShPct - offXShPct, 1),
                DefAttempts: defShots.Count,
                DefGoalsAllowed: defGoals,
                DefExpectedGoalsAllowed: defXg,
                OffenseZones: BuildZoneSplits(offShots),
                DefenseZones: BuildZoneSplits(defShots));
        }

        return new NhlLeagueSpatialSummaryDto(season, shots.Count, profiles);
    }

    public static NhlRinkClashDto? BuildRinkClash(
        string attackingTeam,
        string defendingTeam,
        NhlTeamSpatialProfileDto? atk,
        NhlTeamSpatialProfileDto? def)
    {
        if (atk is null || def is null || atk.OffAttempts == 0 || def.DefAttempts == 0)
            return null;

        var defByZone = def.DefenseZones.ToDictionary(z => z.ZoneLabel, StringComparer.OrdinalIgnoreCase);
        var rows = new List<NhlZoneClashRowDto>();
        double weightedEdge = 0;

        foreach (var oz in atk.OffenseZones)
        {
            var freq = (double)oz.Attempts / atk.OffAttempts * 100.0;
            defByZone.TryGetValue(oz.ZoneLabel, out var dz);
            var defPct = dz?.ActualPct ?? oz.ExpectedPct;
            var proj = (oz.ActualPct + defPct) * 0.5;
            var edge = proj - oz.ExpectedPct;
            weightedEdge += (freq / 100.0) * edge;
            rows.Add(new NhlZoneClashRowDto(oz.ZoneLabel, Math.Round(freq, 1), oz.ActualPct, defPct, Math.Round(proj, 1), Math.Round(edge, 1)));
        }

        return new NhlRinkClashDto(attackingTeam, defendingTeam, Math.Round(weightedEdge, 2), rows);
    }

    private static IReadOnlyList<NhlZoneSpatialDto> BuildZoneSplits(List<NhlShotInput> shots) =>
        shots
            .GroupBy(s => NhlRinkGeometry.ClassifyDangerZone(s.XCoord, s.YCoord))
            .Select(g =>
            {
                var cnt = g.Count();
                var goals = g.Count(x => x.IsGoal);
                var xg = g.Sum(x => NhlGameDnaEngine.EstimateShotXg(x.XCoord, x.YCoord, x.ShotType, x.SituationCode, x.EventType));
                var act = cnt > 0 ? Math.Round((double)goals / cnt * 100.0, 1) : 0.0;
                var exp = cnt > 0 ? Math.Round(xg / cnt * 100.0, 1) : 0.0;
                return new NhlZoneSpatialDto(g.Key, cnt, goals, act, exp, Math.Round(act - exp, 1));
            })
            .OrderByDescending(z => z.Attempts)
            .ToList();
}
