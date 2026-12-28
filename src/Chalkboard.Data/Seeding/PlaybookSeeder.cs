using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Core.Playbook;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chalkboard.Data.Seeding;

public sealed class PlaybookSeeder(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    ILogger<PlaybookSeeder> logger)
{
    private const string EmbeddedSeedResourceName = "Chalkboard.Data.SeedData.plays.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Result<int>> SeedAsync(CancellationToken cancellationToken = default)
    {
        var assembly = typeof(PlaybookSeeder).Assembly;
        await using var stream = assembly.GetManifestResourceStream(EmbeddedSeedResourceName);
        if (stream is null)
        {
            return Result.Failure<int>(
                Error.NotFound("PlaybookSeed.ResourceMissing", $"Embedded resource '{EmbeddedSeedResourceName}' was not found."));
        }

        PlaybookSeedDocument? document;
        try
        {
            document = await JsonSerializer.DeserializeAsync<PlaybookSeedDocument>(stream, JsonOptions, cancellationToken);
        }
        catch (JsonException ex)
        {
            return Result.Failure<int>(
                Error.BadRequest("PlaybookSeed.InvalidJson", $"Failed to parse Playbook seed JSON: {ex.Message}"));
        }

        if (document is null || document.Plays.Count == 0)
        {
            return Result.Failure<int>(
                Error.BadRequest("PlaybookSeed.Empty", "Playbook seed JSON contained no plays."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var existing = await dbContext.PlayDefinitions
            .ToDictionaryAsync(p => p.Slug, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var play in document.Plays)
        {
            var serialized = JsonSerializer.Serialize(play, JsonOptions);
            if (existing.TryGetValue(play.Slug, out var entity))
            {
                entity.Name = play.Name;
                entity.Category = play.Category;
                entity.Difficulty = play.Difficulty;
                entity.Summary = play.Summary;
                entity.SynergyPlayType = play.SynergyPlayType;
                entity.DefinitionJson = serialized;
                entity.UpdatedUtc = now;
            }
            else
            {
                dbContext.PlayDefinitions.Add(new PlayDefinitionEntity
                {
                    Slug = play.Slug,
                    Name = play.Name,
                    Category = play.Category,
                    Difficulty = play.Difficulty,
                    Summary = play.Summary,
                    SynergyPlayType = play.SynergyPlayType,
                    DefinitionJson = serialized,
                    UpdatedUtc = now
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} curated Playbook actions.", document.Plays.Count);
        return Result.Success(document.Plays.Count);
    }
}
