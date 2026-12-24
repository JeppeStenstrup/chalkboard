namespace Chalkboard.Core.Nba;

public sealed record InjuryBeneficiaryDto(
    int PlayerId,
    string PlayerName,
    int GamesWith,
    int GamesWithout,
    double MinutesWithout,
    double DeltaMinutes,
    double PtsWithout,
    double DeltaPts,
    double FgaWithout,
    double DeltaFga,
    double AstWithout,
    double DeltaAst);

public sealed record PlayerInjuryRippleDto(
    string PlayerName,
    string TeamAbbreviation,
    string Status,
    string? InjuryType,
    double? SeasonPtsPerGame,
    double? SeasonMinutesPerGame,
    int TeamGamesWith,
    int TeamGamesWithout,
    int WinsWithout,
    int LossesWithout,
    int WinsWith,
    int LossesWith,
    double? TeamPpgDelta,
    bool HasSplitSample,
    IReadOnlyList<InjuryBeneficiaryDto> Beneficiaries);

/// <summary>
/// Quantifies "With vs. Without" teammate usage, minutes, and team scoring ripples
/// when key rotation players are Out or Doubtful.
/// </summary>
public static class InjuryRippleEngine
{
    public static IReadOnlyList<PlayerInjuryRippleDto> AnalyzeTeamInjuries(
        string teamAbbreviation,
        IReadOnlyList<InjuredPlayerDto> injuries,
        IReadOnlyList<PlayerGameLogDto> teamSeasonLogs,
        int maxInjuries = 2,
        int maxBeneficiaries = 3)
    {
        if (injuries.Count == 0)
        {
            return [];
        }

        var keyInjuries = injuries
            .Where(i =>
                i.Status.Contains("Out", StringComparison.OrdinalIgnoreCase)
                || i.Status.Contains("Doubtful", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(i => i.ImpactPoints)
            .ThenByDescending(i => i.SeasonMinutesPerGame ?? 0)
            .Take(maxInjuries)
            .ToList();

        if (keyInjuries.Count == 0)
        {
            return [];
        }

        var teamLogsByGame = teamSeasonLogs
            .GroupBy(l => l.GameId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var allGameIds = teamLogsByGame.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var results = new List<PlayerInjuryRippleDto>(keyInjuries.Count);

        foreach (var inj in keyInjuries)
        {
            var normTarget = NormalizeName(inj.PlayerName);

            // Match player ID / logs by normalized name
            var playerGames = teamSeasonLogs
                .Where(l => l.Minutes > 0 && string.Equals(NormalizeName(l.PlayerName), normTarget, StringComparison.Ordinal))
                .Select(l => l.GameId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var gamesWith = allGameIds.Where(playerGames.Contains).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var gamesWithout = allGameIds.Where(id => !playerGames.Contains(id)).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var (winsWith, lossesWith, ppgWith) = SummarizeTeamGames(teamLogsByGame, gamesWith);
            var (winsWithout, lossesWithout, ppgWithout) = SummarizeTeamGames(teamLogsByGame, gamesWithout);

            var hasSplit = gamesWith.Count >= 2 && gamesWithout.Count >= 2;
            double? teamPpgDelta = hasSplit ? Math.Round(ppgWithout - ppgWith, 1) : null;

            var beneficiaries = new List<InjuryBeneficiaryDto>();
            if (hasSplit)
            {
                var teammateGroups = teamSeasonLogs
                    .Where(l => !string.Equals(NormalizeName(l.PlayerName), normTarget, StringComparison.Ordinal) && l.Minutes > 0)
                    .GroupBy(l => l.PlayerId);

                foreach (var tg in teammateGroups)
                {
                    var withLogs = tg.Where(l => gamesWith.Contains(l.GameId)).ToList();
                    var withoutLogs = tg.Where(l => gamesWithout.Contains(l.GameId)).ToList();

                    if (withLogs.Count < 2 || withoutLogs.Count < 2)
                    {
                        continue;
                    }

                    var minWith = withLogs.Average(l => l.Minutes);
                    var minWithout = withoutLogs.Average(l => l.Minutes);
                    var ptsWith = withLogs.Average(l => l.Pts);
                    var ptsWithout = withoutLogs.Average(l => l.Pts);
                    var fgaWith = withLogs.Average(l => l.Fga);
                    var fgaWithout = withoutLogs.Average(l => l.Fga);
                    var astWith = withLogs.Average(l => l.Ast);
                    var astWithout = withoutLogs.Average(l => l.Ast);

                    var dMin = Math.Round(minWithout - minWith, 1);
                    var dPts = Math.Round(ptsWithout - ptsWith, 1);
                    var dFga = Math.Round(fgaWithout - fgaWith, 1);
                    var dAst = Math.Round(astWithout - astWith, 1);

                    // Keep players with meaningful positive usage/minute bump
                    if (dMin < 0.8 && dFga < 0.8 && dPts < 1.0)
                    {
                        continue;
                    }

                    beneficiaries.Add(new InjuryBeneficiaryDto(
                        PlayerId: tg.Key,
                        PlayerName: withoutLogs[0].PlayerName,
                        GamesWith: withLogs.Count,
                        GamesWithout: withoutLogs.Count,
                        MinutesWithout: Math.Round(minWithout, 1),
                        DeltaMinutes: dMin,
                        PtsWithout: Math.Round(ptsWithout, 1),
                        DeltaPts: dPts,
                        FgaWithout: Math.Round(fgaWithout, 1),
                        DeltaFga: dFga,
                        AstWithout: Math.Round(astWithout, 1),
                        DeltaAst: dAst));
                }

                beneficiaries = beneficiaries
                    .OrderByDescending(b => b.DeltaFga * 1.2 + b.DeltaMinutes * 0.4 + b.DeltaPts * 0.3)
                    .Take(maxBeneficiaries)
                    .ToList();
            }

            results.Add(new PlayerInjuryRippleDto(
                PlayerName: inj.PlayerName,
                TeamAbbreviation: teamAbbreviation.ToUpperInvariant(),
                Status: inj.Status,
                InjuryType: inj.InjuryType,
                SeasonPtsPerGame: inj.SeasonPtsPerGame,
                SeasonMinutesPerGame: inj.SeasonMinutesPerGame,
                TeamGamesWith: gamesWith.Count,
                TeamGamesWithout: gamesWithout.Count,
                WinsWithout: winsWithout,
                LossesWithout: lossesWithout,
                WinsWith: winsWith,
                LossesWith: lossesWith,
                TeamPpgDelta: teamPpgDelta,
                HasSplitSample: hasSplit,
                Beneficiaries: beneficiaries));
        }

        return results;
    }

    private static (int Wins, int Losses, double AvgPpg) SummarizeTeamGames(
        Dictionary<string, List<PlayerGameLogDto>> teamLogsByGame,
        HashSet<string> gameIds)
    {
        if (gameIds.Count == 0)
        {
            return (0, 0, 0.0);
        }

        var wins = 0;
        var losses = 0;
        var totalPts = 0;

        foreach (var gid in gameIds)
        {
            if (!teamLogsByGame.TryGetValue(gid, out var logs) || logs.Count == 0)
            {
                continue;
            }

            totalPts += logs.Sum(l => l.Pts);
            var wl = logs[0].WinLoss;
            if (string.Equals(wl, "W", StringComparison.OrdinalIgnoreCase))
            {
                wins++;
            }
            else if (string.Equals(wl, "L", StringComparison.OrdinalIgnoreCase))
            {
                losses++;
            }
        }

        var avgPpg = gameIds.Count > 0 ? (double)totalPts / gameIds.Count : 0.0;
        return (wins, losses, avgPpg);
    }

    private static string NormalizeName(string name)
    {
        var cleaned = name.Trim().ToLowerInvariant()
            .Replace(".", string.Empty)
            .Replace("'", string.Empty)
            .Replace("-", " ");
        foreach (var suffix in new[] { " jr", " sr", " iii", " ii", " iv" })
        {
            if (cleaned.EndsWith(suffix, StringComparison.Ordinal))
            {
                cleaned = cleaned[..^suffix.Length].TrimEnd();
            }
        }

        return cleaned;
    }
}
