using Chalkboard.Core.Common;
using Chalkboard.Core.Playbook;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed record PlayTypeEntityOption(
    string Key,
    string EntityType,
    string TeamAbbreviation,
    string DisplayName,
    int? PlayerId,
    int PlayTypeCount);

public sealed record LinkedPlaybookAction(
    string Slug,
    string Name,
    string Category,
    string Difficulty,
    string Summary);

public sealed record PlayTypeStatPairing(
    string PlayType,
    string DisplayName,
    string Description,
    double FrequencyPct,
    double PointsPerPossession,
    double PossessionsPerGame,
    double? FgPct,
    double? EfgPct,
    double? PointsPerGame,
    double? Percentile,
    int GamesPlayed,
    IReadOnlyList<LinkedPlaybookAction> MatchingPlays);

public sealed record PlayTypeBreakdownResult(
    string DisplayName,
    string EntityType,
    string Season,
    IReadOnlyList<PlayTypeStatPairing> PlayTypes);

public sealed class PlayTypePairingService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    public async Task<Result<IReadOnlyList<PlayTypeEntityOption>>> GetEntitiesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var rows = await dbContext.PlayTypeStats
            .AsNoTracking()
            .GroupBy(s => new { s.EntityType, s.TeamAbbreviation, s.TeamName, s.PlayerId, s.PlayerName })
            .Select(g => new
            {
                g.Key.EntityType,
                g.Key.TeamAbbreviation,
                g.Key.TeamName,
                g.Key.PlayerId,
                g.Key.PlayerName,
                Count = g.Count()
            })
            .ToListAsync(cancellationToken);

        var options = rows
            .Select(r =>
            {
                var isPlayer = string.Equals(r.EntityType, "player", StringComparison.OrdinalIgnoreCase);
                var key = isPlayer
                    ? $"player:{r.PlayerId}:{r.TeamAbbreviation}"
                    : $"team:{r.TeamAbbreviation}";
                var display = isPlayer && !string.IsNullOrWhiteSpace(r.PlayerName)
                    ? $"{r.PlayerName} ({r.TeamAbbreviation})"
                    : $"{r.TeamName} ({r.TeamAbbreviation})";
                return new PlayTypeEntityOption(
                    Key: key,
                    EntityType: r.EntityType,
                    TeamAbbreviation: r.TeamAbbreviation,
                    DisplayName: display,
                    PlayerId: r.PlayerId,
                    PlayTypeCount: r.Count);
            })
            .OrderBy(o => o.EntityType)
            .ThenBy(o => o.DisplayName)
            .ToList();

        return Result.Success<IReadOnlyList<PlayTypeEntityOption>>(options);
    }

    public async Task<Result<PlayTypeBreakdownResult>> GetBreakdownAsync(
        PlayTypeEntityOption entity,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = dbContext.PlayTypeStats
            .AsNoTracking()
            .Where(s => s.EntityType == entity.EntityType && s.TeamAbbreviation == entity.TeamAbbreviation);

        if (entity.PlayerId.HasValue)
        {
            query = query.Where(s => s.PlayerId == entity.PlayerId.Value);
        }

        var stats = await query
            .OrderByDescending(s => s.FrequencyPct)
            .ToListAsync(cancellationToken);

        if (stats.Count == 0)
        {
            return Result.Failure<PlayTypeBreakdownResult>(
                Error.NotFound("PlayTypes.NotFound", $"No Synergy play-type stats found for {entity.DisplayName}."));
        }

        var plays = await dbContext.PlayDefinitions
            .AsNoTracking()
            .Where(p => p.SynergyPlayType != null)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        var playsBySynergy = plays
            .GroupBy(p => p.SynergyPlayType!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<LinkedPlaybookAction>)g
                    .Select(p => new LinkedPlaybookAction(p.Slug, p.Name, p.Category, p.Difficulty, p.Summary))
                    .ToList(),
                StringComparer.OrdinalIgnoreCase);

        var pairings = stats
            .Select(s =>
            {
                var info = SynergyPlayTypeCatalog.Describe(s.PlayType);
                playsBySynergy.TryGetValue(s.PlayType, out var matched);
                return new PlayTypeStatPairing(
                    PlayType: s.PlayType,
                    DisplayName: info.DisplayName,
                    Description: info.Description,
                    FrequencyPct: Math.Round((s.FrequencyPct ?? 0) * 100.0, 1),
                    PointsPerPossession: Math.Round(s.PointsPerPossession ?? 0, 2),
                    PossessionsPerGame: Math.Round(s.PossessionsPerGame ?? 0, 1),
                    FgPct: s.FgPct.HasValue ? Math.Round(s.FgPct.Value * 100.0, 1) : null,
                    EfgPct: s.EfgPct.HasValue ? Math.Round(s.EfgPct.Value * 100.0, 1) : null,
                    PointsPerGame: s.PointsPerGame.HasValue ? Math.Round(s.PointsPerGame.Value, 1) : null,
                    Percentile: s.Percentile.HasValue ? Math.Round(s.Percentile.Value * 100.0, 0) : null,
                    GamesPlayed: s.GamesPlayed,
                    MatchingPlays: matched ?? []);
            })
            .ToList();

        return Result.Success(new PlayTypeBreakdownResult(
            DisplayName: entity.DisplayName,
            EntityType: entity.EntityType,
            Season: stats[0].Season,
            PlayTypes: pairings));
    }
}
