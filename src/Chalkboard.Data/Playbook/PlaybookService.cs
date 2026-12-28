using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Core.Playbook;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Playbook;

public sealed class PlaybookService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Result<IReadOnlyList<PlaybookPlay>>> GetAllPlaysAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var rows = await dbContext.PlayDefinitions
            .AsNoTracking()
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Name)
            .ToListAsync(cancellationToken);

        var plays = new List<PlaybookPlay>(rows.Count);
        foreach (var row in rows)
        {
            var deserialized = DeserializePlay(row.Slug, row.DefinitionJson);
            if (!deserialized.TryGetValue(out var play))
            {
                return Result.Failure<IReadOnlyList<PlaybookPlay>>(
                    deserialized.TryGetError(out var error)
                        ? error
                        : Error.Failure("Playbook.DeserializeFailed", $"Failed to load play '{row.Slug}'."));
            }

            plays.Add(play);
        }

        return Result.Success<IReadOnlyList<PlaybookPlay>>(plays);
    }

    public async Task<Result<PlaybookPlay>> GetPlayBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return Result.Failure<PlaybookPlay>(
                Error.BadRequest("Playbook.InvalidSlug", "A play slug is required."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.PlayDefinitions
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == slug, cancellationToken);

        if (entity is null)
        {
            return Result.Failure<PlaybookPlay>(
                Error.NotFound("Playbook.NotFound", $"Play '{slug}' was not found."));
        }

        return DeserializePlay(entity.Slug, entity.DefinitionJson);
    }

    private static Result<PlaybookPlay> DeserializePlay(string slug, string json)
    {
        try
        {
            var play = JsonSerializer.Deserialize<PlaybookPlay>(json, JsonOptions);
            return play is not null
                ? Result.Success(play)
                : Result.Failure<PlaybookPlay>(
                    Error.Failure("Playbook.EmptyDefinition", $"Play definition '{slug}' was empty."));
        }
        catch (JsonException ex)
        {
            return Result.Failure<PlaybookPlay>(
                Error.Failure("Playbook.InvalidJson", $"Play definition '{slug}' has invalid JSON: {ex.Message}"));
        }
    }
}
