namespace Chalkboard.Core.Nba;

/// <summary>
/// Deterministic, explainable 5-factor NBA matchup prediction engine.
/// Produces projected point margin (from favorite team's perspective) and win probability.
/// </summary>
public static class GamePrepPredictionEngine
{
    private const double HomeCourtPoints = 2.5;
    private const double BackToBackPenalty = 2.0;
    private const double LogisticScale = 6.5;

    public static double EstimatePlayerInjuryImpact(
        string status,
        double? minutesPerGame,
        double? ptsPerGame,
        double? pie)
    {
        var missProb = GetMissProbability(status);
        if (missProb <= 0)
        {
            return 0;
        }

        // Base production weight from minutes, scoring, and PIE when available.
        var mpg = minutesPerGame ?? 10.0;
        var ppg = ptsPerGame ?? 4.0;
        var pieBonus = pie.HasValue ? Math.Max(0, (pie.Value - 0.08) * 18.0) : 0.0;

        var rawValue = (mpg / 36.0) * 1.9 + (ppg / 25.0) * 2.1 + pieBonus;
        var clampedValue = Math.Clamp(rawValue, 0.15, 5.5);

        return Math.Round(clampedValue * missProb, 2);
    }

    public static double GetMissProbability(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return 0.25;
        }

        var normalized = status.Trim().ToLowerInvariant();
        if (normalized.Contains("out") || normalized.Contains("susp"))
        {
            return 1.0;
        }
        if (normalized.Contains("doubtful"))
        {
            return 0.75;
        }
        if (normalized.Contains("questionable"))
        {
            return 0.45;
        }
        if (normalized.Contains("day-to-day") || normalized.Contains("day to day"))
        {
            return 0.30;
        }
        if (normalized.Contains("probable"))
        {
            return 0.12;
        }
        return 0.25;
    }

    public static MatchupPredictionDto Predict(
        TeamMatchupSnapshotDto favorite,
        TeamMatchupSnapshotDto opponent,
        bool favoriteIsHome,
        double? spatialDelta = null,
        string? spatialSummary = null)
    {
        // 1. Season Performance (point differential + win% signal)
        var seasonDiffGap = favorite.PointDiff - opponent.PointDiff;
        var winPctGap = favorite.WinPct - opponent.WinPct;
        var seasonDelta = Math.Round(Math.Clamp(seasonDiffGap * 0.55 + winPctGap * 0.04, -10.0, 10.0), 1);
        var seasonSummary = $"{favorite.Abbreviation} {FormatSigned(favorite.PointDiff)} vs {opponent.Abbreviation} {FormatSigned(opponent.PointDiff)} net diff";

        // 2. Recent Form (Last 10 point differential)
        var l10Gap = favorite.Last10PointDiff - opponent.Last10PointDiff;
        var formDelta = Math.Round(Math.Clamp(l10Gap * 0.25, -4.5, 4.5), 1);
        var formSummary = $"L10: {favorite.Abbreviation} {favorite.Last10Wins}-{favorite.Last10Losses} ({FormatSigned(favorite.Last10PointDiff)}) vs {opponent.Abbreviation} {opponent.Last10Wins}-{opponent.Last10Losses} ({FormatSigned(opponent.Last10PointDiff)})";

        // 3. Home-Court Advantage
        var homeDelta = favoriteIsHome ? HomeCourtPoints : -HomeCourtPoints;
        var homeSummary = favoriteIsHome
            ? $"{favorite.Abbreviation} at home (+{HomeCourtPoints:0.0})"
            : $"{opponent.Abbreviation} at home (-{HomeCourtPoints:0.0})";

        // 4. Rest / Back-to-Back Fatigue
        var restDelta = ComputeRestDelta(favorite, opponent, out var restSummary);

        // 5. Injury Impact (opponent missing value minus favorite missing value)
        var favInjuryPenalty = ComputeTeamInjuryPenalty(favorite.Injuries);
        var oppInjuryPenalty = ComputeTeamInjuryPenalty(opponent.Injuries);
        var injuryDelta = Math.Round(oppInjuryPenalty - favInjuryPenalty, 1);
        var injurySummary = BuildInjurySummary(favorite, opponent, favInjuryPenalty, oppInjuryPenalty);

        // 6. Optional Spatial Matchup Edge
        var spatialAdj = spatialDelta.HasValue ? Math.Round(spatialDelta.Value, 1) : 0.0;

        var totalMargin = Math.Round(seasonDelta + formDelta + homeDelta + restDelta + injuryDelta + spatialAdj, 1);

        var rawProb = 1.0 / (1.0 + Math.Exp(-totalMargin / LogisticScale));
        var favWinPct = Math.Round(Math.Clamp(rawProb * 100.0, 5.0, 95.0), 1);
        var oppWinPct = Math.Round(100.0 - favWinPct, 1);

        var favoredAbbr = favWinPct >= 50.0 ? favorite.Abbreviation : opponent.Abbreviation;
        var edge = Math.Abs(favWinPct - 50.0);
        var confidence = edge switch
        {
            < 4.0 => "Toss-up",
            < 10.0 => "Slight Lean",
            < 20.0 => "Favorite",
            _ => "Strong Favorite"
        };

        var factors = new List<PredictionFactorDto>
        {
            new("Season Performance", seasonDelta, seasonSummary),
            new("Recent Form (L10)", formDelta, formSummary),
            new("Home Court", homeDelta, homeSummary),
            new("Rest & Schedule", restDelta, restSummary),
            new("Injury Impact", injuryDelta, injurySummary)
        };

        if (spatialDelta.HasValue)
        {
            factors.Add(new PredictionFactorDto(
                "Spatial Matchup",
                spatialAdj,
                spatialSummary ?? "Zone offense vs. defense efficiency"));
        }

        return new MatchupPredictionDto(
            FavoriteWinProbabilityPct: favWinPct,
            OpponentWinProbabilityPct: oppWinPct,
            ProjectedFavoriteMargin: totalMargin,
            ConfidenceLabel: confidence,
            FavoredTeamAbbreviation: favoredAbbr,
            Factors: factors);
    }

    private static double ComputeTeamInjuryPenalty(IReadOnlyList<InjuredPlayerDto> injuries)
    {
        if (injuries.Count == 0)
        {
            return 0;
        }

        var sum = injuries.Sum(i => i.ImpactPoints);
        // Gentle diminishing returns above 4.5 pts, capped at 8.5 pts
        if (sum <= 4.5)
        {
            return Math.Round(sum, 1);
        }

        var damped = 4.5 + Math.Sqrt((sum - 4.5) * 2.5);
        return Math.Round(Math.Min(damped, 8.5), 1);
    }

    private static double ComputeRestDelta(
        TeamMatchupSnapshotDto favorite,
        TeamMatchupSnapshotDto opponent,
        out string summary)
    {
        double delta = 0;
        var notes = new List<string>();

        if (favorite.IsBackToBack && !opponent.IsBackToBack)
        {
            delta -= BackToBackPenalty;
            notes.Add($"{favorite.Abbreviation} on B2B");
        }
        else if (opponent.IsBackToBack && !favorite.IsBackToBack)
        {
            delta += BackToBackPenalty;
            notes.Add($"{opponent.Abbreviation} on B2B");
        }
        else if (favorite.IsBackToBack && opponent.IsBackToBack)
        {
            notes.Add("Both teams on B2B");
        }

        if (favorite.RestDays.HasValue && opponent.RestDays.HasValue)
        {
            var restDiff = favorite.RestDays.Value - opponent.RestDays.Value;
            if (Math.Abs(restDiff) >= 2 && !favorite.IsBackToBack && !opponent.IsBackToBack)
            {
                var restAdj = Math.Clamp(restDiff * 0.4, -1.2, 1.2);
                delta += restAdj;
                notes.Add($"{favorite.Abbreviation} {favorite.RestDays}d vs {opponent.Abbreviation} {opponent.RestDays}d rest");
            }
            else if (notes.Count == 0)
            {
                notes.Add($"{favorite.Abbreviation} {favorite.RestDays}d vs {opponent.Abbreviation} {opponent.RestDays}d rest");
            }
        }

        summary = notes.Count > 0 ? string.Join(" • ", notes) : "Even rest";
        return Math.Round(delta, 1);
    }

    private static string BuildInjurySummary(
        TeamMatchupSnapshotDto favorite,
        TeamMatchupSnapshotDto opponent,
        double favPenalty,
        double oppPenalty)
    {
        if (favorite.Injuries.Count == 0 && opponent.Injuries.Count == 0)
        {
            return "Both teams healthy";
        }

        return $"{favorite.Abbreviation} -{favPenalty:0.0} ({favorite.Injuries.Count} listed) vs {opponent.Abbreviation} -{oppPenalty:0.0} ({opponent.Injuries.Count} listed)";
    }

    private static string FormatSigned(double val) => val >= 0 ? $"+{val:0.0}" : $"{val:0.0}";
}
