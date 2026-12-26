using Chalkboard.Core.Common;

namespace Chalkboard.Core.Dna;

/// <summary>
/// Pure-domain engine that computes baseline & injury/B2B-adjusted Team DNA profiles,
/// DNA vs. DNA style clashes, style-adjusted predictions with volatility, measurable
/// Keys to the Game, and Post-Game Autopsies across both NBA and NHL.
/// </summary>
public static class TeamDnaEngine
{
    public static Dictionary<string, TeamDnaProfileDto> BuildNbaLeagueDna(
        string season,
        string snapshotDate,
        IReadOnlyList<NbaTeamDnaRawInput> leagueInputs)
    {
        var result = new Dictionary<string, TeamDnaProfileDto>(StringComparer.OrdinalIgnoreCase);
        if (leagueInputs.Count == 0)
            return result;

        var n = leagueInputs.Count;
        var offRimFreqRanks = Rank(leagueInputs, x => x.OffRimFreqPct, higherIsBetter: true);
        var offRimFgRanks = Rank(leagueInputs, x => x.OffRimFgPct, higherIsBetter: true);
        var fg3aRateRanks = Rank(leagueInputs, x => x.Fg3aRatePct, higherIsBetter: true);
        var fg3PctRanks = Rank(leagueInputs, x => x.Fg3Pct, higherIsBetter: true);
        var ftRateRanks = Rank(leagueInputs, x => x.FtRatePct, higherIsBetter: true);
        var orebRanks = Rank(leagueInputs, x => x.OrebPct, higherIsBetter: true);
        var astRanks = Rank(leagueInputs, x => x.AstPct, higherIsBetter: true);
        var paceRanks = Rank(leagueInputs, x => x.Pace, higherIsBetter: true);

        // Defense: lower OppRimFreq = Paint Wall, lower OppRimFg = Rim Deterrence, lower OppFg3a = Perimeter Chase
        var paintWallRanks = Rank(leagueInputs, x => x.OppRimFreqPct, higherIsBetter: false);
        var rimDeterRanks = Rank(leagueInputs, x => x.OppRimFgPct, higherIsBetter: false);
        var perimChaseRanks = Rank(leagueInputs, x => x.OppFg3aRatePct, higherIsBetter: false);
        var opp3PctRanks = Rank(leagueInputs, x => x.OppFg3Pct, higherIsBetter: false);
        var havocRanks = Rank(leagueInputs, x => x.OppTovPerGame, higherIsBetter: true);
        var foulDiscRanks = Rank(leagueInputs, x => x.OppFtRatePct, higherIsBetter: false);

        foreach (var team in leagueInputs)
        {
            var abbr = team.TeamAbbreviation.ToUpperInvariant();
            var notes = new List<string>();

            // Compute active tonight adjustments from injuries + B2B fatigue
            var rimProtectorLoss = team.Injuries.Sum(i => i.MissProbability * Math.Max(0, (i.BlkPerGame ?? 0) - 0.6));
            var threePtShooterLoss = team.Injuries.Sum(i => i.MissProbability * Math.Max(0, (i.Fg3aPerGame ?? 0) - 2.5));
            var playmakerLoss = team.Injuries.Sum(i => i.MissProbability * Math.Max(0, (i.AstPerGame ?? 0) - 3.0));
            var glassLoss = team.Injuries.Sum(i => i.MissProbability * Math.Max(0, (i.RebPerGame ?? 0) - 5.0));

            var b2bPaceDelta = team.IsBackToBack ? -1.4 : 0.0;
            var b2bCloseoutDelta = team.IsBackToBack ? +1.2 : 0.0; // allows more 3s when tired
            var b2bShootingDelta = team.IsBackToBack ? -0.9 : 0.0;
            var b2bHavocDelta = team.IsBackToBack ? -0.8 : 0.0;

            if (team.IsBackToBack)
                notes.Add("B2B fatigue: slower pace (−1.4), softer perimeter closeouts (+1.2% opp 3PA), tired legs (−0.9% 3P%)");
            if (rimProtectorLoss >= 0.7)
                notes.Add($"Rim protector injury impact: Opp Rim FG% +{Math.Min(4.5, rimProtectorLoss * 1.8):0.0}%");
            if (threePtShooterLoss >= 2.0)
                notes.Add($"3PT shooter injury impact: 3PA Rate −{Math.Min(4.0, threePtShooterLoss * 0.45):0.0}%");
            if (playmakerLoss >= 2.0)
                notes.Add($"Creator injury impact: AST% −{Math.Min(5.0, playmakerLoss * 0.7):0.0}%");

            double? activeRimDeter = team.OppRimFgPct.HasValue
                ? team.OppRimFgPct.Value + Math.Min(4.5, rimProtectorLoss * 1.8)
                : null;
            var activeFg3aRate = Math.Max(20.0, team.Fg3aRatePct - Math.Min(4.0, threePtShooterLoss * 0.45));
            var activeFg3Pct = Math.Max(25.0, team.Fg3Pct + b2bShootingDelta - Math.Min(1.5, threePtShooterLoss * 0.15));
            var activeAstPct = Math.Max(40.0, team.AstPct - Math.Min(5.0, playmakerLoss * 0.7));
            var activeOrebPct = Math.Max(15.0, team.OrebPct - Math.Min(3.0, glassLoss * 0.35));
            var activePace = Math.Max(90.0, team.Pace + b2bPaceDelta);
            var activeOppFg3a = team.OppFg3aRatePct + b2bCloseoutDelta;
            var activeHavoc = Math.Max(8.0, team.OppTovPerGame + b2bHavocDelta);

            var axes = new List<TeamDnaAxisDto>
            {
                MakeAxis("rim_attack", "Rim Attack", "Offense", team.OffRimFreqPct, team.OffRimFreqPct, "%", offRimFreqRanks[abbr], n, true),
                MakeAxis("rim_finish", "Rim Finishing", "Offense", team.OffRimFgPct, team.OffRimFgPct, "%", offRimFgRanks[abbr], n, true),
                MakeAxis("three_vol", "3PT Volume", "Offense", team.Fg3aRatePct, activeFg3aRate, "%", fg3aRateRanks[abbr], n, true,
                    threePtShooterLoss >= 2.0 ? "Shooters out" : null),
                MakeAxis("three_acc", "3PT Accuracy", "Offense", team.Fg3Pct, activeFg3Pct, "%", fg3PctRanks[abbr], n, true,
                    team.IsBackToBack ? "B2B legs" : null),
                MakeAxis("ft_pressure", "FT Pressure", "Offense", team.FtRatePct, team.FtRatePct, "%", ftRateRanks[abbr], n, true),
                MakeAxis("oreb", "Offensive Glass", "Offense", team.OrebPct, activeOrebPct, "%", orebRanks[abbr], n, true,
                    glassLoss >= 2.0 ? "Bigs out" : null),
                MakeAxis("ball_movement", "Ball Movement", "Offense", team.AstPct, activeAstPct, "%", astRanks[abbr], n, true,
                    playmakerLoss >= 2.0 ? "Creator out" : null),
                MakeAxis("pace", "Tempo / Pace", "Tempo", team.Pace, activePace, "pts", paceRanks[abbr], n, true,
                    team.IsBackToBack ? "B2B fatigue" : null),

                MakeAxis("paint_wall", "Paint Wall (Rim Freq Allowed)", "Defense", team.OppRimFreqPct, team.OppRimFreqPct, "%", paintWallRanks[abbr], n, false),
                MakeAxis("rim_deter", "Rim Deterrence (Rim FG% Allowed)", "Defense", team.OppRimFgPct, activeRimDeter, "%", rimDeterRanks[abbr], n, false,
                    rimProtectorLoss >= 0.7 ? "Rim protector out" : null),
                MakeAxis("perim_chase", "Perimeter Chase (Opp 3PA)", "Defense", team.OppFg3aRatePct, activeOppFg3a, "%", perimChaseRanks[abbr], n, false,
                    team.IsBackToBack ? "B2B closeouts" : null),
                MakeAxis("three_def", "3PT Contest (Opp 3P%)", "Defense", team.OppFg3Pct, team.OppFg3Pct, "%", opp3PctRanks[abbr], n, false),
                MakeAxis("havoc", "Defensive Havoc (Forced TOV)", "Defense", team.OppTovPerGame, activeHavoc, "pts", havocRanks[abbr], n, true,
                    team.IsBackToBack ? "B2B energy" : null),
                MakeAxis("foul_disc", "Foul Discipline (Opp FTr)", "Defense", team.OppFtRatePct, team.OppFtRatePct, "%", foulDiscRanks[abbr], n, false),
            };

            // Volatility score: high 3PA rate + high margin std dev
            var threeVolPct = fg3aRateRanks[abbr].Percentile;
            var stdComponent = Math.Clamp((team.MarginStdDev - 9.0) * 6.5, 0, 100);
            var volatility = Math.Round(Math.Clamp(threeVolPct * 0.55 + stdComponent * 0.45, 10, 95), 0);
            var volLabel = volatility >= 68 ? "High Variance" : volatility >= 42 ? "Balanced" : "Low Variance";

            var archetypes = BuildNbaArchetypes(axes, volatility, volLabel, team);
            var tagline = string.Join(" • ", archetypes.Select(a => a.Label));

            result[abbr] = new TeamDnaProfileDto(
                Sport: SportKind.Nba,
                Season: season,
                TeamAbbreviation: abbr,
                TeamFullName: team.TeamFullName,
                SnapshotDate: snapshotDate,
                Archetypes: archetypes,
                Axes: axes,
                VolatilityScore: volatility,
                VolatilityLabel: volLabel,
                SummaryTagline: tagline,
                HasActiveAdjustments: notes.Count > 0,
                ActiveAdjustmentNotes: notes);
        }

        return result;
    }

    public static Dictionary<string, TeamDnaProfileDto> BuildNhlLeagueDna(
        string season,
        string snapshotDate,
        IReadOnlyList<NhlTeamDnaRawInput> leagueInputs)
    {
        var result = new Dictionary<string, TeamDnaProfileDto>(StringComparer.OrdinalIgnoreCase);
        if (leagueInputs.Count == 0)
            return result;

        var n = leagueInputs.Count;
        var gfRanks = Rank(leagueInputs, x => x.GoalsForPerGame, higherIsBetter: true);
        var sfRanks = Rank(leagueInputs, x => x.ShotsForPerGame, higherIsBetter: true);
        var slotOffRanks = Rank(leagueInputs, x => x.SlotShotSharePct, higherIsBetter: true);
        var shPctRanks = Rank(leagueInputs, x => x.ShootingPct ?? (x.ShotsForPerGame > 0 ? x.GoalsForPerGame / x.ShotsForPerGame * 100.0 : 10.0), higherIsBetter: true);
        var ppRanks = Rank(leagueInputs, x => x.PowerPlayPct ?? (x.PowerPlayGoalsPerGame * 30.0), higherIsBetter: true);

        var gaRanks = Rank(leagueInputs, x => x.GoalsAgainstPerGame, higherIsBetter: false);
        var saRanks = Rank(leagueInputs, x => x.ShotsAgainstPerGame, higherIsBetter: false);
        var slotDefRanks = Rank(leagueInputs, x => x.OppSlotShotSharePct, higherIsBetter: false);
        var pkRanks = Rank(leagueInputs, x => x.PenaltyKillPct ?? 80.0, higherIsBetter: true);
        var svRanks = Rank(leagueInputs, x => x.TeamSavePct, higherIsBetter: true);

        foreach (var team in leagueInputs)
        {
            var abbr = team.TeamAbbreviation.ToUpperInvariant();
            var notes = new List<string>();

            var b2bSvDelta = team.IsBackToBack ? -0.010 : 0.0;
            var b2bSaDelta = team.IsBackToBack ? +2.2 : 0.0;
            if (team.IsBackToBack)
                notes.Add("B2B fatigue: likely backup goalie (−.010 SV%) and heavier shot volume allowed (+2.2 SA/G)");

            var outGoalie = team.Injuries.Any(i => i.IsGoalie && i.MissProbability >= 0.5);
            var injSkaterImpact = team.Injuries.Where(i => !i.IsGoalie).Sum(i => i.ImpactPoints * i.MissProbability);
            var injGfDelta = Math.Round(-Math.Min(0.45, injSkaterImpact * 0.14), 2);
            var injSvDelta = outGoalie ? -0.012 : 0.0;
            if (outGoalie)
                notes.Add("Starting goalie injury impact (−.012 SV%)");
            if (injSkaterImpact >= 0.8)
                notes.Add($"Skater injuries reduce scoring depth ({injGfDelta:0.00} GF/G)");

            var activeGf = Math.Max(1.8, team.GoalsForPerGame + injGfDelta);
            var activeSv = Math.Max(0.840, team.TeamSavePct + b2bSvDelta + injSvDelta);
            var activeSa = team.ShotsAgainstPerGame + b2bSaDelta;
            var baseShPct = team.ShootingPct ?? (team.ShotsForPerGame > 0 ? Math.Round(team.GoalsForPerGame / team.ShotsForPerGame * 100.0, 1) : 10.0);
            var basePpPct = team.PowerPlayPct ?? Math.Round(Math.Clamp(team.PowerPlayGoalsPerGame * 30.0, 10.0, 35.0), 1);
            var basePkPct = team.PenaltyKillPct ?? 80.0;

            var axes = new List<TeamDnaAxisDto>
            {
                MakeAxis("goal_gen", "Goal Generation", "Offense", team.GoalsForPerGame, activeGf, "g", gfRanks[abbr], n, true,
                    Math.Abs(injGfDelta) >= 0.05 ? "Injuries" : null),
                MakeAxis("shot_vol", "Shot Volume (SF/G)", "Offense", team.ShotsForPerGame, team.ShotsForPerGame, "pts", sfRanks[abbr], n, true),
                MakeAxis("slot_off", "Slot Creation", "Offense", team.SlotShotSharePct, team.SlotShotSharePct, "%", slotOffRanks[abbr], n, true),
                MakeAxis("finishing", "Finishing (SH%)", "Offense", baseShPct, baseShPct, "%", shPctRanks[abbr], n, true),
                MakeAxis("pp_threat", "Power Play (PP%)", "SpecialTeams", basePpPct, basePpPct, "%", ppRanks[abbr], n, true),

                MakeAxis("goal_supp", "Goal Suppression (GA/G)", "Defense", team.GoalsAgainstPerGame, team.GoalsAgainstPerGame, "g", gaRanks[abbr], n, false),
                MakeAxis("shot_supp", "Shot Suppression (SA/G)", "Defense", team.ShotsAgainstPerGame, activeSa, "pts", saRanks[abbr], n, false,
                    team.IsBackToBack ? "B2B legs" : null),
                MakeAxis("slot_def", "Slot Wall (Opp Slot%)", "Defense", team.OppSlotShotSharePct, team.OppSlotShotSharePct, "%", slotDefRanks[abbr], n, false),
                MakeAxis("pk_unit", "Penalty Kill (PK%)", "SpecialTeams", basePkPct, basePkPct, "%", pkRanks[abbr], n, true),
                MakeAxis("goaltending", "Goaltending (SV%)", "Goaltending", team.TeamSavePct, activeSv, "sv%", svRanks[abbr], n, true,
                    outGoalie ? "Goalie injury" : team.IsBackToBack ? "Backup likely" : null),
            };

            var totalEventTempo = team.GoalsForPerGame + team.GoalsAgainstPerGame;
            var volatility = Math.Round(Math.Clamp((totalEventTempo - 4.8) * 28.0 + (team.MarginStdDev - 1.6) * 25.0, 15, 92), 0);
            var volLabel = volatility >= 65 ? "High Variance" : volatility >= 40 ? "Balanced" : "Tight-Checking";

            var archetypes = BuildNhlArchetypes(axes, volatility, volLabel);
            var tagline = string.Join(" • ", archetypes.Select(a => a.Label));

            result[abbr] = new TeamDnaProfileDto(
                Sport: SportKind.Nhl,
                Season: season,
                TeamAbbreviation: abbr,
                TeamFullName: team.TeamFullName,
                SnapshotDate: snapshotDate,
                Archetypes: archetypes,
                Axes: axes,
                VolatilityScore: volatility,
                VolatilityLabel: volLabel,
                SummaryTagline: tagline,
                HasActiveAdjustments: notes.Count > 0,
                ActiveAdjustmentNotes: notes);
        }

        return result;
    }

    public static MatchupDnaClashDto BuildNbaMatchupClash(
        NbaTeamDnaRawInput awayRaw,
        NbaTeamDnaRawInput homeRaw,
        TeamDnaProfileDto awayDna,
        TeamDnaProfileDto homeDna)
    {
        var clashes = new List<StyleClashItemDto>();
        double dnaHomeDelta = 0.0;

        // 1. 3PT Volume vs Perimeter Defense (classic NYK vs UTA trap!)
        AddClash(clashes, ref dnaHomeDelta, "three_clash_away", "3PT Volume vs Perimeter Defense", "Perimeter",
            awayDna, "three_vol", homeDna, "perim_chase",
            awayTeam: awayRaw.TeamAbbreviation, homeTeam: homeRaw.TeamAbbreviation,
            attackIsHome: false, weight: 1.4,
            detailTemplate: "{0} fires {1} 3PA rate (#{2}) against {3}'s #{4} perimeter defense ({5} opp 3PA).");

        AddClash(clashes, ref dnaHomeDelta, "three_clash_home", "3PT Volume vs Perimeter Defense", "Perimeter",
            homeDna, "three_vol", awayDna, "perim_chase",
            awayTeam: awayRaw.TeamAbbreviation, homeTeam: homeRaw.TeamAbbreviation,
            attackIsHome: true, weight: 1.4,
            detailTemplate: "{0} fires {1} 3PA rate (#{2}) against {3}'s #{4} perimeter defense ({5} opp 3PA).");

        // 2. Rim Attack vs Paint Wall & Rim Deterrence
        AddClash(clashes, ref dnaHomeDelta, "rim_clash_away", "Rim Pressure vs Paint Defense", "Paint",
            awayDna, "rim_attack", homeDna, "rim_deter",
            awayTeam: awayRaw.TeamAbbreviation, homeTeam: homeRaw.TeamAbbreviation,
            attackIsHome: false, weight: 1.2,
            detailTemplate: "{0} attacks the rim ({1}, #{2}) into {3}'s #{4} rim deterrence ({5} opp rim FG%).");

        AddClash(clashes, ref dnaHomeDelta, "rim_clash_home", "Rim Pressure vs Paint Defense", "Paint",
            homeDna, "rim_attack", awayDna, "rim_deter",
            awayTeam: awayRaw.TeamAbbreviation, homeTeam: homeRaw.TeamAbbreviation,
            attackIsHome: true, weight: 1.2,
            detailTemplate: "{0} attacks the rim ({1}, #{2}) into {3}'s #{4} rim deterrence ({5} opp rim FG%).");

        // 3. Dual-Defense Contrast callout (Paint Wall vs Rim Deterrence)
        var awayWall = Axis(awayDna, "paint_wall");
        var awayDeter = Axis(awayDna, "rim_deter");
        var homeWall = Axis(homeDna, "paint_wall");
        var homeDeter = Axis(homeDna, "rim_deter");
        if (awayWall is not null && awayDeter is not null && homeWall is not null && homeDeter is not null
            && awayWall.HasData && awayDeter.HasData && homeWall.HasData && homeDeter.HasData
            && awayWall.LeagueRank.HasValue && awayDeter.LeagueRank.HasValue
            && homeWall.LeagueRank.HasValue && homeDeter.LeagueRank.HasValue
            && (awayWall.Percentile >= 65 || awayDeter.Percentile >= 65)
            && (homeWall.Percentile >= 65 || homeDeter.Percentile >= 65))
        {
            var awayStyle = awayWall.Percentile >= awayDeter.Percentile
                ? $"Paint Wall (#{awayWall.LeagueRank} lowest Rim Freq {awayWall.FormattedActive})"
                : $"Rim Deterrence (#{awayDeter.LeagueRank} lowest Rim FG% {awayDeter.FormattedActive})";
            var homeStyle = homeWall.Percentile >= homeDeter.Percentile
                ? $"Paint Wall (#{homeWall.LeagueRank} lowest Rim Freq {homeWall.FormattedActive})"
                : $"Rim Deterrence (#{homeDeter.LeagueRank} lowest Rim FG% {homeDeter.FormattedActive})";

            clashes.Add(new StyleClashItemDto(
                Key: "def_contrast",
                Title: "Defensive Identity Contrast",
                Category: "Defense",
                AdvantageTeam: homeRaw.DefRating <= awayRaw.DefRating ? homeRaw.TeamAbbreviation : awayRaw.TeamAbbreviation,
                ImpactScore: 1.1,
                Severity: "Watch",
                Detail: $"Two strong interior defenses with distinct styles: {awayRaw.TeamAbbreviation} relies on {awayStyle}, while {homeRaw.TeamAbbreviation} relies on {homeStyle}.",
                AwayStatBacking: $"{awayRaw.TeamAbbreviation}: DefRtg {awayRaw.DefRating:0.0} • {awayStyle}",
                HomeStatBacking: $"{homeRaw.TeamAbbreviation}: DefRtg {homeRaw.DefRating:0.0} • {homeStyle}"));
        }

        // 4. Offensive Glass battle
        AddClash(clashes, ref dnaHomeDelta, "glass_away", "Second-Chance Glass Battle", "Possessions",
            awayDna, "oreb", homeDna, "paint_wall",
            awayTeam: awayRaw.TeamAbbreviation, homeTeam: homeRaw.TeamAbbreviation,
            attackIsHome: false, weight: 0.8,
            detailTemplate: "{0} crashes the offensive glass ({1}, #{2}) against {3}'s interior shell ({5}, #{4}).");

        // 5. FT Pressure vs Foul Discipline
        AddClash(clashes, ref dnaHomeDelta, "ft_home", "Whistle & Foul Trouble", "Possessions",
            homeDna, "ft_pressure", awayDna, "foul_disc",
            awayTeam: awayRaw.TeamAbbreviation, homeTeam: homeRaw.TeamAbbreviation,
            attackIsHome: true, weight: 0.9,
            detailTemplate: "{0} draws fouls at {1} FTr (#{2}) vs {3}'s #{4} foul discipline ({5} opp FTr).");

        dnaHomeDelta = Math.Round(Math.Clamp(dnaHomeDelta, -3.5, 3.5), 1);

        // 6-factor DNA-adjusted NBA prediction (from Home perspective)
        var seasonDelta = Math.Round(Math.Clamp((homeRaw.NetRating - awayRaw.NetRating) * 0.55, -10.0, 10.0), 1);
        var formDelta = Math.Round(Math.Clamp((homeRaw.Last10PointDiff - awayRaw.Last10PointDiff) * 0.25, -4.5, 4.5), 1);
        var homeCourtDelta = 2.5;
        var restDelta = ComputeRestDelta(homeRaw.IsBackToBack, awayRaw.IsBackToBack, homeRaw.RestDays, awayRaw.RestDays, 2.0, homeRaw.TeamAbbreviation, awayRaw.TeamAbbreviation, out var restSummary);
        var homeInjPen = ComputeInjuryPenalty(homeRaw.Injuries);
        var awayInjPen = ComputeInjuryPenalty(awayRaw.Injuries);
        var injDelta = Math.Round(awayInjPen - homeInjPen, 1);

        var macroMargin = Math.Round(seasonDelta + formDelta + homeCourtDelta + restDelta + injDelta, 1);
        var totalMargin = Math.Round(macroMargin + dnaHomeDelta, 1);

        var combinedVol = Math.Round((awayDna.VolatilityScore + homeDna.VolatilityScore) * 0.5, 0);
        // High-variance matchups flatten extreme win probabilities slightly (fatter upset tail!)
        var logisticScale = 6.5 + (combinedVol >= 62 ? 1.1 : 0.0);
        var homeWinPct = Math.Round(Math.Clamp(100.0 / (1.0 + Math.Exp(-totalMargin / logisticScale)), 6.0, 94.0), 1);
        var awayWinPct = Math.Round(100.0 - homeWinPct, 1);

        var volLabel = combinedVol >= 65 ? "High Upset Risk" : combinedVol >= 45 ? "Moderate Variance" : "Predictable Script";
        var volReason = combinedVol >= 65
            ? $"High 3PT/scoring variance ({awayRaw.TeamAbbreviation} {awayRaw.Fg3aRatePct:0.0}% / {homeRaw.TeamAbbreviation} {homeRaw.Fg3aRatePct:0.0}% 3PA rate) widens the blowout & upset tail."
            : $"Controlled tempo & lower 3PT variance favor the higher-process team.";

        var factors = new List<UnifiedPredictionFactorDto>
        {
            new("Season Net Rating", seasonDelta, $"{homeRaw.TeamAbbreviation} {Signed(homeRaw.NetRating)} vs {awayRaw.TeamAbbreviation} {Signed(awayRaw.NetRating)}"),
            new("Recent Form (L10)", formDelta, $"{homeRaw.TeamAbbreviation} {homeRaw.Last10Wins}-{homeRaw.Last10Losses} ({Signed(homeRaw.Last10PointDiff)}) vs {awayRaw.TeamAbbreviation} {awayRaw.Last10Wins}-{awayRaw.Last10Losses} ({Signed(awayRaw.Last10PointDiff)})"),
            new("Home Court", homeCourtDelta, $"{homeRaw.TeamAbbreviation} at home (+2.5)"),
            new("Rest & Schedule", restDelta, restSummary),
            new("Injury Impact", injDelta, $"{homeRaw.TeamAbbreviation} −{homeInjPen:0.0} ({homeRaw.Injuries.Count}) vs {awayRaw.TeamAbbreviation} −{awayInjPen:0.0} ({awayRaw.Injuries.Count})"),
            new("Matchup DNA Clash", dnaHomeDelta, dnaHomeDelta >= 0.4 ? $"Style clash favors {homeRaw.TeamAbbreviation} ({Signed(dnaHomeDelta)})" : dnaHomeDelta <= -0.4 ? $"Style clash favors {awayRaw.TeamAbbreviation} ({Signed(dnaHomeDelta)})" : "Balanced style matchup")
        };

        var prediction = new UnifiedMatchupPredictionDto(
            HomeWinProbabilityPct: homeWinPct,
            AwayWinProbabilityPct: awayWinPct,
            ProjectedHomeMargin: totalMargin,
            MarginUnit: "pts",
            ConfidenceLabel: ConfidenceFromProb(homeWinPct),
            FavoredTeamAbbreviation: homeWinPct >= 50.0 ? homeRaw.TeamAbbreviation : awayRaw.TeamAbbreviation,
            VolatilityScore: combinedVol,
            VolatilityLabel: volLabel,
            VolatilityReason: volReason,
            MacroHomeMargin: macroMargin,
            DnaClashHomeDelta: dnaHomeDelta,
            Factors: factors);

        var alerts = BuildLookOutForAlerts(clashes, awayRaw.TeamAbbreviation, homeRaw.TeamAbbreviation);

        var awayKeys = BuildNbaKeys(awayRaw, homeRaw, awayDna, homeDna);
        var homeKeys = BuildNbaKeys(homeRaw, awayRaw, homeDna, awayDna);

        return new MatchupDnaClashDto(awayDna, homeDna, prediction, alerts, clashes, awayKeys, homeKeys);
    }

    public static MatchupDnaClashDto BuildNhlMatchupClash(
        NhlTeamDnaRawInput awayRaw,
        NhlTeamDnaRawInput homeRaw,
        TeamDnaProfileDto awayDna,
        TeamDnaProfileDto homeDna)
    {
        var clashes = new List<StyleClashItemDto>();
        double dnaHomeDelta = 0.0;

        AddClash(clashes, ref dnaHomeDelta, "nhl_slot_away", "Slot Creation vs Slot Defense", "Slot",
            awayDna, "slot_off", homeDna, "slot_def",
            awayRaw.TeamAbbreviation, homeRaw.TeamAbbreviation, attackIsHome: false, weight: 0.28,
            detailTemplate: "{0} generates {1} of shots from the slot (#{2}) vs {3}'s #{4} slot defense ({5} allowed).");

        AddClash(clashes, ref dnaHomeDelta, "nhl_slot_home", "Slot Creation vs Slot Defense", "Slot",
            homeDna, "slot_off", awayDna, "slot_def",
            awayRaw.TeamAbbreviation, homeRaw.TeamAbbreviation, attackIsHome: true, weight: 0.28,
            detailTemplate: "{0} generates {1} of shots from the slot (#{2}) vs {3}'s #{4} slot defense ({5} allowed).");

        AddClash(clashes, ref dnaHomeDelta, "nhl_vol_home", "Shot Volume vs Shot Suppression", "Possession",
            homeDna, "shot_vol", awayDna, "shot_supp",
            awayRaw.TeamAbbreviation, homeRaw.TeamAbbreviation, attackIsHome: true, weight: 0.22,
            detailTemplate: "{0} averages {1} SF/G (#{2}) against {3}'s #{4} shot suppression ({5} SA/G).");

        AddClash(clashes, ref dnaHomeDelta, "nhl_st_away", "Power Play vs Penalty Kill", "SpecialTeams",
            awayDna, "pp_threat", homeDna, "pk_unit",
            awayRaw.TeamAbbreviation, homeRaw.TeamAbbreviation, attackIsHome: false, weight: 0.20,
            detailTemplate: "{0} converts at {1} PP% (#{2}) against {3}'s #{4} penalty kill ({5} PK%).");

        AddClash(clashes, ref dnaHomeDelta, "nhl_st_home", "Power Play vs Penalty Kill", "SpecialTeams",
            homeDna, "pp_threat", awayDna, "pk_unit",
            awayRaw.TeamAbbreviation, homeRaw.TeamAbbreviation, attackIsHome: true, weight: 0.20,
            detailTemplate: "{0} converts at {1} PP% (#{2}) against {3}'s #{4} penalty kill ({5} PK%).");

        var homeSv = Axis(homeDna, "goaltending");
        var awaySv = Axis(awayDna, "goaltending");
        if (homeSv is not null && awaySv is not null && homeSv.ActiveValue.HasValue && awaySv.ActiveValue.HasValue)
        {
            var svDiff = (homeSv.ActiveValue.Value - awaySv.ActiveValue.Value) * 28.0;
            dnaHomeDelta += Math.Clamp(svDiff, -0.35, 0.35);
            var advTeam = svDiff >= 0 ? homeRaw.TeamAbbreviation : awayRaw.TeamAbbreviation;
            var homeSvRank = homeSv.LeagueRank.HasValue ? $" (#{homeSv.LeagueRank.Value})" : "";
            var awaySvRank = awaySv.LeagueRank.HasValue ? $" (#{awaySv.LeagueRank.Value})" : "";
            clashes.Add(new StyleClashItemDto(
                Key: "nhl_goalie",
                Title: "Goaltending Edge",
                Category: "Goaltending",
                AdvantageTeam: advTeam,
                ImpactScore: Math.Round(Math.Abs(svDiff), 2),
                Severity: Math.Abs(svDiff) >= 0.20 ? "High" : "Watch",
                Detail: $"{homeRaw.TeamAbbreviation} active SV% {homeSv.FormattedActive}{homeSvRank} vs {awayRaw.TeamAbbreviation} {awaySv.FormattedActive}{awaySvRank}.",
                AwayStatBacking: $"{awayRaw.TeamAbbreviation}: {awaySv.FormattedActive} SV%{(awayRaw.IsBackToBack ? " (B2B backup risk)" : "")}",
                HomeStatBacking: $"{homeRaw.TeamAbbreviation}: {homeSv.FormattedActive} SV%{(homeRaw.IsBackToBack ? " (B2B backup risk)" : "")}"));
        }

        dnaHomeDelta = Math.Round(Math.Clamp(dnaHomeDelta, -0.65, 0.65), 2);

        var homeGd = homeRaw.GoalsForPerGame - homeRaw.GoalsAgainstPerGame;
        var awayGd = awayRaw.GoalsForPerGame - awayRaw.GoalsAgainstPerGame;
        var seasonDelta = Math.Round(Math.Clamp((homeGd - awayGd) * 0.65, -1.6, 1.6), 2);
        var formDelta = Math.Round(Math.Clamp((homeRaw.Last10GoalDiff - awayRaw.Last10GoalDiff) * 0.22, -0.7, 0.7), 2);
        var homeIceDelta = 0.28;
        var restDelta = Math.Round(ComputeRestDelta(homeRaw.IsBackToBack, awayRaw.IsBackToBack, homeRaw.RestDays, awayRaw.RestDays, 0.35, homeRaw.TeamAbbreviation, awayRaw.TeamAbbreviation, out var restSummary), 2);
        var homeInjPen = Math.Min(0.45, homeRaw.Injuries.Sum(i => i.ImpactPoints * i.MissProbability) * 0.10);
        var awayInjPen = Math.Min(0.45, awayRaw.Injuries.Sum(i => i.ImpactPoints * i.MissProbability) * 0.10);
        var injDelta = Math.Round(awayInjPen - homeInjPen, 2);
        var macroMargin = Math.Round(seasonDelta + formDelta + homeIceDelta + restDelta + injDelta, 2);
        var totalMargin = Math.Round(macroMargin + dnaHomeDelta, 2);

        var combinedVol = Math.Round((awayDna.VolatilityScore + homeDna.VolatilityScore) * 0.5, 0);
        var homeWinPct = Math.Round(Math.Clamp(100.0 / (1.0 + Math.Exp(-totalMargin / 1.15)), 12.0, 88.0), 1);
        var awayWinPct = Math.Round(100.0 - homeWinPct, 1);

        var factors = new List<UnifiedPredictionFactorDto>
        {
            new("Season Goal Diff", seasonDelta, $"{homeRaw.TeamAbbreviation} {Signed(homeGd)} vs {awayRaw.TeamAbbreviation} {Signed(awayGd)} GF−GA/G"),
            new("Recent Form (L10)", formDelta, $"{homeRaw.TeamAbbreviation} {homeRaw.Last10Wins}-{homeRaw.Last10Losses} vs {awayRaw.TeamAbbreviation} {awayRaw.Last10Wins}-{awayRaw.Last10Losses}"),
            new("Home Ice", homeIceDelta, $"{homeRaw.TeamAbbreviation} at home (+0.28g)"),
            new("Rest & B2B", restDelta, restSummary),
            new("Injury Impact", injDelta, $"{homeRaw.TeamAbbreviation} −{homeInjPen:0.00}g ({homeRaw.Injuries.Count}) vs {awayRaw.TeamAbbreviation} −{awayInjPen:0.00}g ({awayRaw.Injuries.Count})"),
            new("Matchup DNA Clash", dnaHomeDelta, dnaHomeDelta >= 0.10 ? $"Style/goalie edge to {homeRaw.TeamAbbreviation}" : dnaHomeDelta <= -0.10 ? $"Style/goalie edge to {awayRaw.TeamAbbreviation}" : "Even style matchup")
        };

        var prediction = new UnifiedMatchupPredictionDto(
            HomeWinProbabilityPct: homeWinPct,
            AwayWinProbabilityPct: awayWinPct,
            ProjectedHomeMargin: totalMargin,
            MarginUnit: "goals",
            ConfidenceLabel: ConfidenceFromProb(homeWinPct),
            FavoredTeamAbbreviation: homeWinPct >= 50.0 ? homeRaw.TeamAbbreviation : awayRaw.TeamAbbreviation,
            VolatilityScore: combinedVol,
            VolatilityLabel: combinedVol >= 65 ? "High Upset Risk" : combinedVol >= 42 ? "Moderate Variance" : "Tight-Checking",
            VolatilityReason: combinedVol >= 65 ? "High combined goal/event pace raises goaltending-swing upset risk." : "Low-event, tight-checking script favors disciplined defense.",
            MacroHomeMargin: macroMargin,
            DnaClashHomeDelta: dnaHomeDelta,
            Factors: factors);

        var alerts = BuildLookOutForAlerts(clashes, awayRaw.TeamAbbreviation, homeRaw.TeamAbbreviation);
        var awayKeys = BuildNhlKeys(awayRaw, homeRaw);
        var homeKeys = BuildNhlKeys(homeRaw, awayRaw);

        return new MatchupDnaClashDto(awayDna, homeDna, prediction, alerts, clashes, awayKeys, homeKeys);
    }

    public static PostGameAutopsyDto BuildAutopsy(
        string gameId,
        SportKind sport,
        string gameDate,
        string awayTeam,
        string homeTeam,
        UnifiedMatchupPredictionDto preGamePrediction,
        IReadOnlyList<GameKeyConditionDto> preGameKeys,
        PostGameActualMetrics actual,
        bool hadPreGameSnapshot,
        DateTime? snapshotCapturedUtc,
        IReadOnlyList<TeamDnaAxisComparisonDto>? expectedVsActual = null)
    {
        var homeWon = actual.HomeScore > actual.AwayScore;
        var winner = homeWon ? homeTeam : awayTeam;
        var margin = Math.Abs(actual.HomeScore - actual.AwayScore);
        var predictedHome = preGamePrediction.HomeWinProbabilityPct >= 50.0;
        var correct = homeWon == predictedHome;
        var favProb = Math.Max(preGamePrediction.HomeWinProbabilityPct, preGamePrediction.AwayWinProbabilityPct);
        var wasUpset = !correct && favProb >= 58.0;

        var graded = preGameKeys.Select(k => GradeKey(k, awayTeam, homeTeam, actual)).ToList();

        var headline = wasUpset
            ? $"Upset — {winner} won by {margin} despite {preGamePrediction.FavoredTeamAbbreviation} entering as a {favProb:0.0}% favorite"
            : correct
                ? $"Script Held — {winner} covered the pre-game lean ({favProb:0.0}% favorite) by {margin}"
                : $"Toss-Up Flip — {winner} took a close one by {margin}";

        var heldCount = graded.Count(g => g.Verdict == "Held");
        var brokeCount = graded.Count(g => g.Verdict == "Broke");
        var whyParts = new List<string>();
        if (actual.StyleProcessEdgeHome.HasValue && actual.ShootingLuckEdgeHome.HasValue)
        {
            var proc = actual.StyleProcessEdgeHome.Value;
            var luck = actual.ShootingLuckEdgeHome.Value;
            var procWinner = proc >= 0 ? homeTeam : awayTeam;
            var luckWinner = luck >= 0 ? homeTeam : awayTeam;
            whyParts.Add($"Process edge: {procWinner} ({Signed(Math.Abs(proc))} pts) • Shot-making luck: {luckWinner} ({Signed(Math.Abs(luck))} pts).");
        }
        if (graded.Count > 0)
            whyParts.Add($"Pre-game keys graded: {heldCount} held, {brokeCount} broke.");

        var whySummary = whyParts.Count > 0
            ? string.Join(" ", whyParts)
            : $"{winner} won {Math.Max(actual.HomeScore, actual.AwayScore)}–{Math.Min(actual.HomeScore, actual.AwayScore)} against a pre-game {preGamePrediction.FavoredTeamAbbreviation} {favProb:0.0}% projection.";

        return new PostGameAutopsyDto(
            GameId: gameId,
            Sport: sport,
            GameDate: gameDate,
            AwayTeam: awayTeam,
            HomeTeam: homeTeam,
            AwayScore: actual.AwayScore,
            HomeScore: actual.HomeScore,
            HadPreGameSnapshot: hadPreGameSnapshot,
            SnapshotCapturedUtc: snapshotCapturedUtc,
            PreGamePrediction: preGamePrediction,
            PredictionCorrect: correct,
            WasUpset: wasUpset,
            OutcomeHeadline: headline,
            WhyItHappenedSummary: whySummary,
            StyleProcessEdgeHome: actual.StyleProcessEdgeHome,
            ShootingLuckEdgeHome: actual.ShootingLuckEdgeHome,
            GradedKeys: graded,
            ExpectedVsActualStats: expectedVsActual ?? []);
    }

    private static GradedKeyConditionDto GradeKey(
        GameKeyConditionDto key,
        string awayTeam,
        string homeTeam,
        PostGameActualMetrics actual)
    {
        var isHome = string.Equals(key.TeamAbbreviation, homeTeam, StringComparison.OrdinalIgnoreCase);
        double? val = key.MetricKey switch
        {
            "team_fg3_pct" => isHome ? actual.HomeFg3Pct : actual.AwayFg3Pct,
            "opp_fg3_pct" => isHome ? actual.AwayFg3Pct : actual.HomeFg3Pct,
            "team_efg_pct" => isHome ? actual.HomeEfgPct : actual.AwayEfgPct,
            "team_oreb" => isHome ? actual.HomeOreb : actual.AwayOreb,
            "team_tov" => isHome ? actual.HomeTov : actual.AwayTov,
            "team_ft_rate" => isHome ? actual.HomeFtRatePct : actual.AwayFtRatePct,
            "team_shots" => isHome ? actual.HomeShots : actual.AwayShots,
            "team_sv_pct" => isHome ? actual.HomeSavePct : actual.AwaySavePct,
            "team_goals" => isHome ? actual.HomeScore : actual.AwayScore,
            "opp_goals" => isHome ? actual.AwayScore : actual.HomeScore,
            _ => null
        };

        if (!val.HasValue)
        {
            return new GradedKeyConditionDto(key, null, "—", "Unavailable", "Box-score metric not available for this game.");
        }

        var passed = key.GreaterOrEqual ? val.Value >= key.TargetThreshold : val.Value <= key.TargetThreshold;
        var display = key.MetricKey.Contains("sv_pct")
            ? $"{val.Value:.000}"
            : key.MetricKey.Contains("pct") || key.MetricKey.Contains("rate")
                ? $"{val.Value:0.0}%"
                : $"{val.Value:0.0}";

        var verdict = passed ? "Held" : "Broke";
        var summary = passed
            ? $"Hit target ({display} vs {key.TargetDescription})"
            : $"Missed target ({display} vs {key.TargetDescription})";

        return new GradedKeyConditionDto(key, val, display, verdict, summary);
    }

    private static List<GameKeyConditionDto> BuildNbaKeys(
        NbaTeamDnaRawInput team,
        NbaTeamDnaRawInput opp,
        TeamDnaProfileDto teamDna,
        TeamDnaProfileDto oppDna)
    {
        var keys = new List<GameKeyConditionDto>();
        var abbr = team.TeamAbbreviation;
        var oppAbbr = opp.TeamAbbreviation;

        // Key 1: Perimeter battle
        var opp3Target = Math.Round(Math.Clamp(opp.Fg3Pct - 0.5, 33.0, 38.0), 1);
        keys.Add(new GameKeyConditionDto(
            KeyId: $"{abbr}_opp3",
            TeamAbbreviation: abbr,
            Title: $"Contain {oppAbbr} from 3",
            TargetDescription: $"Opp 3P% ≤ {opp3Target:0.0}%",
            MetricKey: "opp_fg3_pct",
            TargetThreshold: opp3Target,
            GreaterOrEqual: false,
            BackingContext: $"{oppAbbr} shoots {opp.Fg3Pct:0.0}% on {opp.Fg3aRatePct:0.0}% 3PA rate."));

        // Key 2: Efficiency / Shot-making
        var efgTarget = Math.Round(Math.Clamp(team.EfgPct, 51.0, 57.0), 1);
        keys.Add(new GameKeyConditionDto(
            KeyId: $"{abbr}_efg",
            TeamAbbreviation: abbr,
            Title: "Hit Baseline Shot Efficiency",
            TargetDescription: $"Team eFG% ≥ {efgTarget:0.0}%",
            MetricKey: "team_efg_pct",
            TargetThreshold: efgTarget,
            GreaterOrEqual: true,
            BackingContext: $"{abbr} season eFG% {team.EfgPct:0.0}% vs {oppAbbr} opp eFG% {opp.OppEfgPct:0.0}%."));

        // Key 3: Ball security vs havoc
        var tovTarget = Math.Round(Math.Clamp(opp.OppTovPerGame - 0.5, 11.0, 15.0), 0);
        keys.Add(new GameKeyConditionDto(
            KeyId: $"{abbr}_tov",
            TeamAbbreviation: abbr,
            Title: "Protect the Ball",
            TargetDescription: $"Turnovers ≤ {tovTarget:0}",
            MetricKey: "team_tov",
            TargetThreshold: tovTarget,
            GreaterOrEqual: false,
            BackingContext: $"{oppAbbr} forces {opp.OppTovPerGame:0.0} TOV/G (#{Axis(oppDna, "havoc")?.LeagueRank ?? 15})."));

        return keys;
    }

    private static List<GameKeyConditionDto> BuildNhlKeys(
        NhlTeamDnaRawInput team,
        NhlTeamDnaRawInput opp)
    {
        var abbr = team.TeamAbbreviation;
        var oppAbbr = opp.TeamAbbreviation;
        var svTarget = Math.Round(Math.Clamp(team.TeamSavePct, 0.895, 0.920), 3);
        var shotTarget = Math.Round(Math.Clamp(team.ShotsForPerGame, 27.0, 34.0), 0);
        var goalLimit = Math.Round(Math.Clamp(Math.Floor(opp.GoalsForPerGame), 2.0, 3.0), 0);

        return
        [
            new($"{abbr}_sv", abbr, "Goaltending Benchmark", $"Team SV% ≥ {svTarget:.000}", "team_sv_pct", svTarget, true,
                $"{abbr} averages {team.TeamSavePct:.000} SV%{(team.IsBackToBack ? " (B2B backup risk)" : "")}."),
            new($"{abbr}_shots", abbr, "Drive Shot Volume", $"Shots ≥ {shotTarget:0}", "team_shots", shotTarget, true,
                $"{abbr} averages {team.ShotsForPerGame:0.0} SF/G vs {oppAbbr} {opp.ShotsAgainstPerGame:0.0} SA/G."),
            new($"{abbr}_ga", abbr, $"Limit {oppAbbr} Scoring", $"Goals Allowed ≤ {goalLimit:0}", "opp_goals", goalLimit, false,
                $"{oppAbbr} averages {opp.GoalsForPerGame:0.00} GF/G.")
        ];
    }

    private static void AddClash(
        List<StyleClashItemDto> clashes,
        ref double dnaHomeDelta,
        string key,
        string title,
        string category,
        TeamDnaProfileDto attackDna,
        string attackAxisKey,
        TeamDnaProfileDto defenseDna,
        string defenseAxisKey,
        string awayTeam,
        string homeTeam,
        bool attackIsHome,
        double weight,
        string detailTemplate)
    {
        var atk = Axis(attackDna, attackAxisKey);
        var def = Axis(defenseDna, defenseAxisKey);
        if (atk is null || def is null || !atk.HasData || !def.HasData || !atk.LeagueRank.HasValue || !def.LeagueRank.HasValue)
            return;

        // Positive clashScore = attack dominates defense weakness (e.g., 85th pct offense vs 20th pct defense)
        var rawEdge = (atk.Percentile - def.Percentile) / 100.0;
        var impact = Math.Round(rawEdge * weight, 2);
        dnaHomeDelta += attackIsHome ? impact : -impact;

        var atkTeam = attackIsHome ? homeTeam : awayTeam;
        var defTeam = attackIsHome ? awayTeam : homeTeam;
        var advTeam = rawEdge >= 0 ? atkTeam : defTeam;
        var absEdge = Math.Abs(rawEdge);
        var severity = absEdge >= 0.45 ? "High" : absEdge >= 0.25 ? "Watch" : "Balanced";

        if (absEdge < 0.18)
            return;

        var detail = string.Format(
            detailTemplate,
            atkTeam, atk.FormattedActive, atk.LeagueRank,
            defTeam, def.LeagueRank, def.FormattedActive);

        clashes.Add(new StyleClashItemDto(
            Key: key,
            Title: title,
            Category: category,
            AdvantageTeam: advTeam,
            ImpactScore: Math.Round(Math.Abs(impact), 2),
            Severity: severity,
            Detail: detail,
            AwayStatBacking: attackIsHome
                ? $"{awayTeam}: {def.Label} {def.FormattedActive} (#{def.LeagueRank})"
                : $"{awayTeam}: {atk.Label} {atk.FormattedActive} (#{atk.LeagueRank})",
            HomeStatBacking: attackIsHome
                ? $"{homeTeam}: {atk.Label} {atk.FormattedActive} (#{atk.LeagueRank})"
                : $"{homeTeam}: {def.Label} {def.FormattedActive} (#{def.LeagueRank})"));
    }

    private static List<StyleClashItemDto> BuildLookOutForAlerts(
        IReadOnlyList<StyleClashItemDto> clashes,
        string awayTeam,
        string homeTeam)
    {
        var merged = new List<StyleClashItemDto>();

        foreach (var group in clashes.GroupBy(c => (c.Category, c.Title)))
        {
            var ordered = group
                .OrderByDescending(c => Math.Abs(c.ImpactScore))
                .ToList();

            if (ordered.Count == 1)
            {
                merged.Add(ordered[0]);
                continue;
            }

            var primary = ordered[0];
            var secondary = ordered[1];
            var isTwoWay = !string.Equals(primary.AdvantageTeam, secondary.AdvantageTeam, StringComparison.OrdinalIgnoreCase);

            var title = isTwoWay ? $"Two-Way {primary.Title}" : primary.Title;
            var advantageTeam = isTwoWay ? "Both" : primary.AdvantageTeam;
            var severity = ordered.Any(c => c.Severity == "High")
                ? "High"
                : ordered.Any(c => c.Severity == "Watch")
                    ? "Watch"
                    : "Balanced";

            merged.Add(new StyleClashItemDto(
                Key: $"{primary.Category.ToLowerInvariant()}_clash_combined",
                Title: title,
                Category: primary.Category,
                AdvantageTeam: advantageTeam,
                ImpactScore: Math.Round(ordered.Max(c => Math.Abs(c.ImpactScore)), 2),
                Severity: severity,
                Detail: $"{primary.Detail} {secondary.Detail}",
                AwayStatBacking: MergeStatBacking(primary.AwayStatBacking, secondary.AwayStatBacking, awayTeam),
                HomeStatBacking: MergeStatBacking(primary.HomeStatBacking, secondary.HomeStatBacking, homeTeam)));
        }

        return merged
            .OrderByDescending(c => Math.Abs(c.ImpactScore))
            .Take(4)
            .ToList();
    }

    private static string MergeStatBacking(string first, string second, string teamAbbreviation)
    {
        if (string.Equals(first, second, StringComparison.Ordinal))
            return first;

        var prefix = $"{teamAbbreviation}: ";
        var secondBody = second.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? second[prefix.Length..]
            : second;

        return $"{first} • {secondBody}";
    }

    private static List<TeamArchetypeBadgeDto> BuildNbaArchetypes(
        IReadOnlyList<TeamDnaAxisDto> axes,
        double volatility,
        string volLabel,
        NbaTeamDnaRawInput raw)
    {
        var badges = new List<TeamArchetypeBadgeDto>();
        var byKey = axes.ToDictionary(a => a.Key);

        if (byKey["three_vol"].Percentile >= 72)
            badges.Add(new("3PT Bomber", "Offense", "accent", $"#{byKey["three_vol"].LeagueRank} 3PA Rate ({byKey["three_vol"].FormattedActive})"));
        else if (byKey["rim_attack"].Percentile >= 72)
            badges.Add(new("Rim Pressure", "Offense", "accent", $"#{byKey["rim_attack"].LeagueRank} Rim Freq ({byKey["rim_attack"].FormattedActive})"));
        else if (byKey["ball_movement"].Percentile >= 72)
            badges.Add(new("Motion Offense", "Offense", "accent", $"#{byKey["ball_movement"].LeagueRank} AST% ({byKey["ball_movement"].FormattedActive})"));
        else if (byKey["pace"].Percentile <= 28)
            badges.Add(new("Half-Court Grinder", "Tempo", "neutral", $"#{byKey["pace"].LeagueRank} Pace ({byKey["pace"].FormattedActive})"));

        if (byKey["paint_wall"].Percentile >= 72)
            badges.Add(new("Paint Wall", "Defense", "positive", $"#{byKey["paint_wall"].LeagueRank} Lowest Opp Rim Freq ({byKey["paint_wall"].FormattedActive})"));
        else if (byKey["rim_deter"].Percentile >= 72)
            badges.Add(new("Rim Deterrence", "Defense", "positive", $"#{byKey["rim_deter"].LeagueRank} Lowest Opp Rim FG% ({byKey["rim_deter"].FormattedActive})"));
        else if (byKey["perim_chase"].Percentile >= 72)
            badges.Add(new("Perimeter Chase", "Defense", "positive", $"#{byKey["perim_chase"].LeagueRank} Lowest Opp 3PA ({byKey["perim_chase"].FormattedActive})"));
        else if (byKey["havoc"].Percentile >= 72)
            badges.Add(new("Havoc Defense", "Defense", "positive", $"#{byKey["havoc"].LeagueRank} Forced TOV ({byKey["havoc"].FormattedActive}/G)"));

        if (byKey["oreb"].Percentile >= 75 && badges.Count < 3)
            badges.Add(new("Glass Crasher", "Offense", "info", $"#{byKey["oreb"].LeagueRank} ORB% ({byKey["oreb"].FormattedActive})"));

        if (badges.Count < 3)
            badges.Add(new(volLabel, "Volatility", volatility >= 68 ? "warning" : "neutral", $"Volatility {volatility:0}/100 (σ {raw.MarginStdDev:0.0} pts)"));

        return badges.Take(3).ToList();
    }

    private static List<TeamArchetypeBadgeDto> BuildNhlArchetypes(
        IReadOnlyList<TeamDnaAxisDto> axes,
        double volatility,
        string volLabel)
    {
        var badges = new List<TeamArchetypeBadgeDto>();
        var byKey = axes.ToDictionary(a => a.Key);

        if (byKey["goal_gen"].Percentile >= 72)
            badges.Add(new("High-Octane Offense", "Offense", "accent", $"#{byKey["goal_gen"].LeagueRank} GF/G ({byKey["goal_gen"].FormattedActive})"));
        else if (byKey["slot_off"].Percentile >= 72)
            badges.Add(new("Slot Hunters", "Offense", "accent", $"#{byKey["slot_off"].LeagueRank} Slot Share ({byKey["slot_off"].FormattedActive})"));
        else if (byKey["shot_vol"].Percentile >= 72)
            badges.Add(new("Volume Shooters", "Offense", "accent", $"#{byKey["shot_vol"].LeagueRank} SF/G ({byKey["shot_vol"].FormattedActive})"));

        if (byKey["goaltending"].Percentile >= 72)
            badges.Add(new("Brick-Wall Goaltending", "Goaltending", "positive", $"#{byKey["goaltending"].LeagueRank} SV% ({byKey["goaltending"].FormattedActive})"));
        else if (byKey["goal_supp"].Percentile >= 72)
            badges.Add(new("Shutdown Defense", "Defense", "positive", $"#{byKey["goal_supp"].LeagueRank} GA/G ({byKey["goal_supp"].FormattedActive})"));
        else if (byKey["slot_def"].Percentile >= 72)
            badges.Add(new("Slot Wall", "Defense", "positive", $"#{byKey["slot_def"].LeagueRank} Opp Slot% ({byKey["slot_def"].FormattedActive})"));

        if (badges.Count < 3)
            badges.Add(new(volLabel, "Volatility", volatility >= 65 ? "warning" : "neutral", $"Volatility {volatility:0}/100"));

        return badges.Take(3).ToList();
    }

    private static TeamDnaAxisDto? Axis(TeamDnaProfileDto dna, string key) =>
        dna.Axes.FirstOrDefault(a => a.Key == key);

    private static TeamDnaAxisDto MakeAxis(
        string key, string label, string category, double? baseline, double? active,
        string unit, (int? Rank, double Percentile) ranking, int leagueSize, bool higherIsBetter, string? adjustmentNote = null) =>
        new(key, label, category,
            baseline.HasValue ? Math.Round(baseline.Value, 3) : null,
            active.HasValue ? Math.Round(active.Value, 3) : null,
            unit,
            ranking.Rank, leagueSize, ranking.Percentile, higherIsBetter, adjustmentNote);

    private static Dictionary<string, (int? Rank, double Percentile)> Rank<T>(
        IReadOnlyList<T> items,
        Func<T, double?> selector,
        bool higherIsBetter) where T : class
    {
        var map = new Dictionary<string, (int? Rank, double Percentile)>(StringComparer.OrdinalIgnoreCase);
        if (items.Count == 0)
            return map;

        static string GetAbbr(T item, int fallbackIdx) => item switch
        {
            NbaTeamDnaRawInput nba => nba.TeamAbbreviation.ToUpperInvariant(),
            NhlTeamDnaRawInput nhl => nhl.TeamAbbreviation.ToUpperInvariant(),
            _ => fallbackIdx.ToString()
        };

        var valid = new List<(T Item, double Value)>(items.Count);
        for (int idx = 0; idx < items.Count; idx++)
        {
            var val = selector(items[idx]);
            if (val.HasValue)
                valid.Add((items[idx], val.Value));
            else
                map[GetAbbr(items[idx], idx)] = (null, 0.0);
        }

        if (valid.Count == 0)
            return map;

        var ordered = (higherIsBetter
                ? valid.OrderByDescending(x => x.Value)
                : valid.OrderBy(x => x.Value))
            .ToList();

        var minVal = ordered.Min(x => x.Value);
        var maxVal = ordered.Max(x => x.Value);
        var allTied = Math.Abs(maxVal - minVal) < 0.001;

        int i = 0;
        while (i < ordered.Count)
        {
            int j = i;
            while (j + 1 < ordered.Count && Math.Abs(ordered[j + 1].Value - ordered[i].Value) < 0.001)
                j++;

            int? rank = allTied || ordered.Count <= 1 ? null : i + 1;
            double pct;
            if (allTied || ordered.Count <= 1)
            {
                pct = 50.0;
            }
            else
            {
                var avgIdx = (i + j) / 2.0;
                pct = Math.Round((1.0 - avgIdx / (ordered.Count - 1.0)) * 100.0, 0);
            }

            for (int k = i; k <= j; k++)
            {
                map[GetAbbr(ordered[k].Item, k)] = (rank, pct);
            }

            i = j + 1;
        }
        return map;
    }

    private static double ComputeRestDelta(
        bool homeB2b, bool awayB2b, int? homeRest, int? awayRest, double b2bPenalty,
        string homeAbbr, string awayAbbr, out string summary)
    {
        double delta = 0;
        var notes = new List<string>();
        if (homeB2b && !awayB2b) { delta -= b2bPenalty; notes.Add($"{homeAbbr} on B2B"); }
        else if (awayB2b && !homeB2b) { delta += b2bPenalty; notes.Add($"{awayAbbr} on B2B"); }
        else if (homeB2b && awayB2b) { notes.Add("Both on B2B"); }

        if (homeRest.HasValue && awayRest.HasValue && notes.Count == 0)
            notes.Add($"{homeAbbr} {homeRest}d vs {awayAbbr} {awayRest}d rest");

        summary = notes.Count > 0 ? string.Join(" • ", notes) : "Even rest";
        return delta;
    }

    private static double ComputeInjuryPenalty(IReadOnlyList<TeamDnaInputInjury> injuries)
    {
        if (injuries.Count == 0) return 0;
        var sum = injuries.Sum(i => i.ImpactPoints);
        if (sum <= 4.5) return Math.Round(sum, 1);
        return Math.Round(Math.Min(4.5 + Math.Sqrt((sum - 4.5) * 2.5), 8.5), 1);
    }

    private static string ConfidenceFromProb(double homeWinPct)
    {
        var edge = Math.Abs(homeWinPct - 50.0);
        return edge switch
        {
            < 4.0 => "Toss-up",
            < 10.0 => "Slight Lean",
            < 20.0 => "Favorite",
            _ => "Strong Favorite"
        };
    }

    private static string Signed(double v) => v >= 0 ? $"+{v:0.0}" : $"{v:0.0}";
}
