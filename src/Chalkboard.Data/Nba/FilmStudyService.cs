using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed record FilmGameSummary(
    string GameId,
    string GameDate,
    string HomeTeamAbbreviation,
    string AwayTeamAbbreviation,
    int HomeScore,
    int AwayScore,
    int EventCount,
    int ClutchEventCount,
    int TagCount);

public sealed record PlayTagOption(int Id, string Slug, string Name, string Category);

public sealed record PossessionTagDto(
    long Id,
    string GameId,
    int ActionNumber,
    int? PlayDefinitionId,
    string? PlaySlug,
    string? PlayName,
    string TagLabel,
    string Notes,
    DateTime CreatedUtc,
    string? GameLabel = null,
    int? Period = null,
    string? FormattedClock = null,
    string? EventDescription = null);

public sealed record PlayByPlayEventDto(
    long Id,
    string GameId,
    int ActionNumber,
    int Period,
    string FormattedClock,
    string? TeamAbbreviation,
    string? PlayerName,
    string ActionType,
    string? SubType,
    string Description,
    int ScoreHome,
    int ScoreAway,
    int ScoreMargin,
    bool IsFieldGoal,
    string? ShotResult,
    int? XLegacy,
    int? YLegacy,
    bool IsClutch,
    string? ScoringRunLabel,
    PlayMatchSuggestion? SuggestedPlay,
    IReadOnlyList<PossessionTagDto> Tags);

public sealed record GameTimelineResult(
    FilmGameSummary Game,
    IReadOnlyList<PlayByPlayEventDto> Events,
    int ScoringRunEventCount);

public sealed class FilmStudyService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    public async Task<Result<IReadOnlyList<FilmGameSummary>>> GetGamesAsync(
        int? userId = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var games = await dbContext.Games
            .AsNoTracking()
            .OrderByDescending(g => g.GameDate)
            .ThenByDescending(g => g.GameId)
            .ToListAsync(cancellationToken);

        if (games.Count == 0)
        {
            return Result.Success<IReadOnlyList<FilmGameSummary>>([]);
        }

        var eventStats = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .GroupBy(e => e.GameId)
            .Select(g => new
            {
                GameId = g.Key,
                Count = g.Count(),
                ClutchCount = g.Count(e =>
                    e.IsClutch || (e.Period >= 4 && e.SecondsRemaining <= 300.0 && Math.Abs(e.ScoreMargin) <= 5))
            })
            .ToDictionaryAsync(x => x.GameId, cancellationToken);

        var tagCounts = userId is > 0
            ? await dbContext.PossessionTags
                .AsNoTracking()
                .Where(t => t.UserId == userId.Value)
                .GroupBy(t => t.GameId)
                .Select(g => new { GameId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.GameId, x => x.Count, cancellationToken)
            : new Dictionary<string, int>();

        var summaries = games
            .Select(g =>
            {
                eventStats.TryGetValue(g.GameId, out var stat);
                tagCounts.TryGetValue(g.GameId, out var tags);
                return new FilmGameSummary(
                    GameId: g.GameId,
                    GameDate: g.GameDate,
                    HomeTeamAbbreviation: g.HomeTeamAbbreviation ?? "HOME",
                    AwayTeamAbbreviation: g.AwayTeamAbbreviation ?? "AWAY",
                    HomeScore: g.HomeScore ?? 0,
                    AwayScore: g.AwayScore ?? 0,
                    EventCount: stat?.Count ?? 0,
                    ClutchEventCount: stat?.ClutchCount ?? 0,
                    TagCount: tags);
            })
            .ToList();

        return Result.Success<IReadOnlyList<FilmGameSummary>>(summaries);
    }

    public async Task<Result<IReadOnlyList<PlayTagOption>>> GetPlayOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var options = await dbContext.PlayDefinitions
            .AsNoTracking()
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Name)
            .Select(p => new PlayTagOption(p.Id, p.Slug, p.Name, p.Category))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PlayTagOption>>(options);
    }

    public async Task<Result<GameTimelineResult>> GetGameTimelineAsync(
        string gameId,
        int? userId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(gameId))
        {
            return Result.Failure<GameTimelineResult>(
                Error.BadRequest("FilmStudy.InvalidGameId", "A game ID is required."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var game = await dbContext.Games
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.GameId == gameId, cancellationToken);

        if (game is null)
        {
            return Result.Failure<GameTimelineResult>(
                Error.NotFound("FilmStudy.GameNotFound", $"Game '{gameId}' was not found."));
        }

        var rawEvents = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .Where(e => e.GameId == gameId)
            .OrderBy(e => e.Period)
            .ThenBy(e => e.ActionNumber)
            .ToListAsync(cancellationToken);

        var homeAbbr = game.HomeTeamAbbreviation ?? "HOME";
        var awayAbbr = game.AwayTeamAbbreviation ?? "AWAY";

        var scoringPoints = rawEvents
            .Select(e => new ScoringEventPoint(e.ActionNumber, e.Period, e.ScoreHome, e.ScoreAway, e.TeamAbbreviation))
            .ToList();
        var runMap = ScoringRunDetector.DetectRuns(scoringPoints, homeAbbr, awayAbbr);

        var tags = userId is > 0
            ? await dbContext.PossessionTags
                .AsNoTracking()
                .Include(t => t.PlayDefinition)
                .Where(t => t.GameId == gameId && t.UserId == userId.Value)
                .OrderByDescending(t => t.CreatedUtc)
                .ToListAsync(cancellationToken)
            : [];

        var tagsByAction = tags
            .GroupBy(t => t.ActionNumber)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<PossessionTagDto>)g.Select(t => new PossessionTagDto(
                    Id: t.Id,
                    GameId: t.GameId,
                    ActionNumber: t.ActionNumber,
                    PlayDefinitionId: t.PlayDefinitionId,
                    PlaySlug: t.PlayDefinition?.Slug,
                    PlayName: t.PlayDefinition?.Name,
                    TagLabel: t.TagLabel,
                    Notes: t.Notes,
                    CreatedUtc: t.CreatedUtc)).ToList());

        var events = new List<PlayByPlayEventDto>(rawEvents.Count);
        var clutchCount = 0;
        var runEventCount = 0;

        foreach (var ev in rawEvents)
        {
            var isClutch = ScoringRunDetector.IsClutchSituation(ev.IsClutch, ev.Period, ev.SecondsRemaining, ev.ScoreMargin);
            if (isClutch)
            {
                clutchCount++;
            }

            runMap.TryGetValue(ev.ActionNumber, out var runLabel);
            if (!string.IsNullOrWhiteSpace(runLabel))
            {
                runEventCount++;
            }

            tagsByAction.TryGetValue(ev.ActionNumber, out var eventTags);

            var suggestedPlay = PlayByPlayPlayMatcher.MatchEvent(
                ev.ActionType,
                ev.SubType,
                ev.Description,
                ev.XLegacy,
                ev.YLegacy);

            events.Add(new PlayByPlayEventDto(
                Id: ev.Id,
                GameId: ev.GameId,
                ActionNumber: ev.ActionNumber,
                Period: ev.Period,
                FormattedClock: ScoringRunDetector.FormatClock(ev.Clock),
                TeamAbbreviation: ev.TeamAbbreviation,
                PlayerName: ev.PlayerName,
                ActionType: ev.ActionType,
                SubType: ev.SubType,
                Description: ev.Description,
                ScoreHome: ev.ScoreHome,
                ScoreAway: ev.ScoreAway,
                ScoreMargin: ev.ScoreMargin,
                IsFieldGoal: ev.IsFieldGoal,
                ShotResult: ev.ShotResult,
                XLegacy: ev.XLegacy,
                YLegacy: ev.YLegacy,
                IsClutch: isClutch,
                ScoringRunLabel: runLabel,
                SuggestedPlay: suggestedPlay,
                Tags: eventTags ?? []));
        }

        var summary = new FilmGameSummary(
            GameId: game.GameId,
            GameDate: game.GameDate,
            HomeTeamAbbreviation: homeAbbr,
            AwayTeamAbbreviation: awayAbbr,
            HomeScore: game.HomeScore ?? 0,
            AwayScore: game.AwayScore ?? 0,
            EventCount: events.Count,
            ClutchEventCount: clutchCount,
            TagCount: tags.Count);

        return Result.Success(new GameTimelineResult(summary, events, runEventCount));
    }

    public async Task<Result<PossessionTagDto>> AddPossessionTagAsync(
        int? userId,
        string gameId,
        int actionNumber,
        int? playDefinitionId,
        string? tagLabel,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        if (userId is null or <= 0)
        {
            return Result.Failure<PossessionTagDto>(
                Error.Unauthorized("FilmStudy.SignInRequired", "Sign in to save personal possession tags."));
        }

        if (string.IsNullOrWhiteSpace(gameId))
        {
            return Result.Failure<PossessionTagDto>(
                Error.BadRequest("FilmStudy.InvalidGameId", "A game ID is required."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        PlayDefinitionEntity? play = null;
        if (playDefinitionId.HasValue)
        {
            play = await dbContext.PlayDefinitions
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == playDefinitionId.Value, cancellationToken);
            if (play is null)
            {
                return Result.Failure<PossessionTagDto>(
                    Error.NotFound("FilmStudy.PlayNotFound", "Selected Playbook action was not found."));
            }
        }

        var resolvedLabel = !string.IsNullOrWhiteSpace(tagLabel)
            ? tagLabel.Trim()
            : play?.Name ?? string.Empty;

        if (string.IsNullOrWhiteSpace(resolvedLabel))
        {
            return Result.Failure<PossessionTagDto>(
                Error.BadRequest("FilmStudy.MissingLabel", "Choose a Playbook action or enter a tag label."));
        }

        var entity = new PossessionTagEntity
        {
            UserId = userId.Value,
            GameId = gameId,
            ActionNumber = actionNumber,
            PlayDefinitionId = play?.Id,
            TagLabel = resolvedLabel.Length <= 80 ? resolvedLabel : resolvedLabel[..80],
            Notes = (notes ?? string.Empty).Trim() is { Length: > 1000 } longNotes
                ? longNotes[..1000]
                : (notes ?? string.Empty).Trim(),
            CreatedUtc = DateTime.UtcNow
        };

        dbContext.PossessionTags.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new PossessionTagDto(
            Id: entity.Id,
            GameId: entity.GameId,
            ActionNumber: entity.ActionNumber,
            PlayDefinitionId: entity.PlayDefinitionId,
            PlaySlug: play?.Slug,
            PlayName: play?.Name,
            TagLabel: entity.TagLabel,
            Notes: entity.Notes,
            CreatedUtc: entity.CreatedUtc));
    }

    public async Task<Result> DeletePossessionTagAsync(
        int? userId,
        long tagId,
        CancellationToken cancellationToken = default)
    {
        if (userId is null or <= 0)
        {
            return Result.Failure(
                Error.Unauthorized("FilmStudy.SignInRequired", "Sign in to manage your possession tags."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.PossessionTags
            .FirstOrDefaultAsync(t => t.Id == tagId && t.UserId == userId.Value, cancellationToken);

        if (entity is null)
        {
            return Result.Failure(
                Error.NotFound("FilmStudy.TagNotFound", "Possession tag was not found."));
        }

        dbContext.PossessionTags.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<PossessionTagDto>>> SearchTaggedPossessionsAsync(
        int? userId,
        string? searchQuery = null,
        int? playDefinitionId = null,
        CancellationToken cancellationToken = default)
    {
        if (userId is null or <= 0)
        {
            return Result.Success<IReadOnlyList<PossessionTagDto>>([]);
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = dbContext.PossessionTags
            .AsNoTracking()
            .Include(t => t.PlayDefinition)
            .Where(t => t.UserId == userId.Value)
            .AsQueryable();

        if (playDefinitionId.HasValue)
        {
            query = query.Where(t => t.PlayDefinitionId == playDefinitionId.Value);
        }

        var rows = await query
            .OrderByDescending(t => t.CreatedUtc)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return Result.Success<IReadOnlyList<PossessionTagDto>>([]);
        }

        var gameIds = rows.Select(r => r.GameId).Distinct().ToList();
        var games = await dbContext.Games
            .AsNoTracking()
            .Where(g => gameIds.Contains(g.GameId))
            .ToDictionaryAsync(g => g.GameId, cancellationToken);

        var events = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .Where(e => gameIds.Contains(e.GameId))
            .Select(e => new { e.GameId, e.ActionNumber, e.Period, e.Clock, e.Description })
            .ToListAsync(cancellationToken);

        var eventLookup = events.ToDictionary(e => (e.GameId, e.ActionNumber));

        var dtos = rows
            .Select(t =>
            {
                games.TryGetValue(t.GameId, out var g);
                eventLookup.TryGetValue((t.GameId, t.ActionNumber), out var ev);
                var gameLabel = g is not null
                    ? $"{g.AwayTeamAbbreviation} @ {g.HomeTeamAbbreviation} ({g.GameDate})"
                    : t.GameId;

                return new PossessionTagDto(
                    Id: t.Id,
                    GameId: t.GameId,
                    ActionNumber: t.ActionNumber,
                    PlayDefinitionId: t.PlayDefinitionId,
                    PlaySlug: t.PlayDefinition?.Slug,
                    PlayName: t.PlayDefinition?.Name,
                    TagLabel: t.TagLabel,
                    Notes: t.Notes,
                    CreatedUtc: t.CreatedUtc,
                    GameLabel: gameLabel,
                    Period: ev?.Period,
                    FormattedClock: ev is not null ? ScoringRunDetector.FormatClock(ev.Clock) : null,
                    EventDescription: ev?.Description);
            })
            .ToList();

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            var term = searchQuery.Trim();
            dtos = dtos
                .Where(d =>
                    d.TagLabel.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || d.Notes.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (d.PlayName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (d.EventDescription?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (d.GameLabel?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        return Result.Success<IReadOnlyList<PossessionTagDto>>(dtos);
    }
}
