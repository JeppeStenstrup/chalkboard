using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Core.Nhl;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nhl;

public sealed record NhlFilmGameSummary(
    string GameId,
    string GameDate,
    string AwayTeamAbbreviation,
    string HomeTeamAbbreviation,
    int? AwayScore,
    int? HomeScore,
    int EventCount,
    int ReplayCount,
    int TagCount);

public sealed record NhlMomentTagDto(
    long Id,
    string GameId,
    int EventId,
    string TagLabel,
    string Notes,
    DateTime CreatedUtc,
    string? GameLabel = null,
    int? Period = null,
    string? TimeInPeriod = null,
    string? EventDescription = null);

public sealed record NhlFilmEventDto(
    NhlPlayByPlayEventEntity Event,
    bool IsClutch,
    IReadOnlyList<NhlMomentTagDto> Tags);

public sealed record NhlFilmTimelineResult(
    NhlGameEntity Game,
    IReadOnlyList<NhlFilmEventDto> Events,
    IReadOnlyList<NhlGoalReplayDto> Replays);

public sealed class NhlFilmStudyService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<Result<IReadOnlyList<NhlFilmGameSummary>>> GetGamesWithPbpAsync(
        int? userId = null,
        CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var eventCounts = await dbContext.NhlPlayByPlayEvents.AsNoTracking()
            .GroupBy(e => e.GameId)
            .Select(g => new { GameId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.GameId, x => x.Count, StringComparer.OrdinalIgnoreCase, ct);

        if (eventCounts.Count == 0)
            return Result.Success<IReadOnlyList<NhlFilmGameSummary>>([]);

        var eventGameIds = eventCounts.Keys.ToList();

        var replayCounts = await dbContext.NhlGoalReplays.AsNoTracking()
            .GroupBy(r => r.GameId)
            .Select(g => new { GameId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.GameId, x => x.Count, StringComparer.OrdinalIgnoreCase, ct);

        var tagCounts = userId is > 0
            ? await dbContext.PossessionTags.AsNoTracking()
                .Where(t => t.UserId == userId.Value && eventGameIds.Contains(t.GameId))
                .GroupBy(t => t.GameId)
                .Select(g => new { GameId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.GameId, x => x.Count, StringComparer.OrdinalIgnoreCase, ct)
            : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        var games = await dbContext.NhlGames.AsNoTracking()
            .Where(g => eventGameIds.Contains(g.GameId))
            .OrderByDescending(g => g.GameDate).ThenByDescending(g => g.GameId)
            .ToListAsync(ct);

        var list = games.Select(g => new NhlFilmGameSummary(
            g.GameId, g.GameDate, g.AwayTeamAbbreviation, g.HomeTeamAbbreviation,
            g.AwayScore, g.HomeScore,
            eventCounts.GetValueOrDefault(g.GameId),
            replayCounts.GetValueOrDefault(g.GameId),
            tagCounts.GetValueOrDefault(g.GameId))).ToList();

        return Result.Success<IReadOnlyList<NhlFilmGameSummary>>(list);
    }

    public async Task<Result<NhlFilmTimelineResult>> GetGameTimelineAsync(
        string gameId,
        int? userId = null,
        CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var game = await dbContext.NhlGames.AsNoTracking().FirstOrDefaultAsync(g => g.GameId == gameId, ct);
        if (game is null)
            return Result.Failure<NhlFilmTimelineResult>(Error.NotFound("NhlFilm.GameNotFound", $"NHL game '{gameId}' not found."));

        var events = await dbContext.NhlPlayByPlayEvents.AsNoTracking()
            .Where(e => e.GameId == gameId)
            .OrderBy(e => e.Period).ThenBy(e => e.EventId)
            .ToListAsync(ct);

        var tags = userId is > 0
            ? await dbContext.PossessionTags.AsNoTracking()
                .Where(t => t.UserId == userId.Value && t.GameId == gameId)
                .OrderByDescending(t => t.CreatedUtc)
                .ToListAsync(ct)
            : [];

        var tagsByEvent = tags.GroupBy(t => t.ActionNumber)
            .ToDictionary(g => g.Key, g => g.Select(t => new NhlMomentTagDto(
                t.Id, t.GameId, t.ActionNumber, t.TagLabel, t.Notes, t.CreatedUtc)).ToList());

        var rows = events.Select(e =>
        {
            var isClutch = e.Period >= 3 && Math.Abs(e.ScoreHome - e.ScoreAway) <= 1;
            return new NhlFilmEventDto(e, isClutch, tagsByEvent.GetValueOrDefault(e.EventId) ?? []);
        }).ToList();

        var replayEntities = await dbContext.NhlGoalReplays.AsNoTracking()
            .Where(r => r.GameId == gameId)
            .OrderBy(r => r.Period).ThenBy(r => r.EventId)
            .ToListAsync(ct);

        var replays = replayEntities.Select(entity =>
        {
            List<NhlGoalReplayFrame> frames;
            try { frames = JsonSerializer.Deserialize<List<NhlGoalReplayFrame>>(entity.FramesJson, JsonOptions) ?? []; }
            catch (JsonException) { frames = []; }
            return new NhlGoalReplayDto(entity.GameId, entity.EventId, entity.Period, entity.TimeInPeriod,
                entity.TeamAbbreviation, entity.ScorerPlayerId, entity.ScorerName, entity.Description,
                entity.HomeTeamAbbreviation, entity.AwayTeamAbbreviation, frames);
        }).ToList();

        return Result.Success(new NhlFilmTimelineResult(game, rows, replays));
    }

    public async Task<Result<NhlMomentTagDto>> SaveTagAsync(
        int? userId,
        string gameId,
        int eventId,
        string tagLabel,
        string notes,
        CancellationToken ct = default)
    {
        if (userId is not > 0)
            return Result.Failure<NhlMomentTagDto>(Error.Unauthorized("NhlFilm.AuthRequired", "Sign in to save personal film tags."));

        if (string.IsNullOrWhiteSpace(tagLabel))
            return Result.Failure<NhlMomentTagDto>(Error.BadRequest("NhlFilm.TagRequired", "A tag label is required."));

        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var entity = new PossessionTagEntity
        {
            UserId = userId.Value,
            GameId = gameId,
            ActionNumber = eventId,
            TagLabel = tagLabel.Trim(),
            Notes = notes.Trim(),
            CreatedUtc = DateTime.UtcNow
        };
        dbContext.PossessionTags.Add(entity);
        await dbContext.SaveChangesAsync(ct);

        return Result.Success(new NhlMomentTagDto(entity.Id, entity.GameId, entity.ActionNumber, entity.TagLabel, entity.Notes, entity.CreatedUtc));
    }

    public async Task<Result> DeleteTagAsync(int? userId, long tagId, CancellationToken ct = default)
    {
        if (userId is not > 0)
            return Result.Failure(Error.Unauthorized("NhlFilm.AuthRequired", "Sign in to manage film tags."));

        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var tag = await dbContext.PossessionTags.FirstOrDefaultAsync(t => t.Id == tagId && t.UserId == userId.Value, ct);
        if (tag is null)
            return Result.Failure(Error.NotFound("NhlFilm.TagNotFound", "Tag not found."));

        dbContext.PossessionTags.Remove(tag);
        await dbContext.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<NhlMomentTagDto>>> GetTaggedMomentsAsync(
        int? userId,
        string? search = null,
        CancellationToken ct = default)
    {
        if (userId is not > 0)
            return Result.Success<IReadOnlyList<NhlMomentTagDto>>([]);

        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var nhlGameIds = await dbContext.NhlGames.AsNoTracking().Select(g => g.GameId).ToListAsync(ct);
        var tags = await dbContext.PossessionTags.AsNoTracking()
            .Where(t => t.UserId == userId.Value && nhlGameIds.Contains(t.GameId))
            .OrderByDescending(t => t.CreatedUtc)
            .ToListAsync(ct);

        if (tags.Count == 0)
            return Result.Success<IReadOnlyList<NhlMomentTagDto>>([]);

        var taggedGameIds = tags.Select(t => t.GameId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var games = await dbContext.NhlGames.AsNoTracking()
            .Where(g => taggedGameIds.Contains(g.GameId))
            .ToDictionaryAsync(g => g.GameId, StringComparer.OrdinalIgnoreCase, ct);

        var list = tags.Select(t =>
        {
            games.TryGetValue(t.GameId, out var g);
            var label = g is null ? t.GameId : $"{g.AwayTeamAbbreviation} {g.AwayScore} @ {g.HomeTeamAbbreviation} {g.HomeScore} ({g.GameDate})";
            return new NhlMomentTagDto(t.Id, t.GameId, t.ActionNumber, t.TagLabel, t.Notes, t.CreatedUtc, label);
        }).AsEnumerable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            list = list.Where(t => t.TagLabel.Contains(term, StringComparison.OrdinalIgnoreCase)
                                   || t.Notes.Contains(term, StringComparison.OrdinalIgnoreCase)
                                   || (t.GameLabel?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return Result.Success<IReadOnlyList<NhlMomentTagDto>>(list.ToList());
    }
}
