using System.Diagnostics;
using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chalkboard.Data.Ingestion;

public sealed class NbaDataIngestionService(
    ChalkboardDbContext dbContext,
    IngestionOptions options,
    ILogger<NbaDataIngestionService> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Result<IngestionSummary>> IngestAsync(
        string? dataDirectoryOverride = null,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var dataDir = Path.GetFullPath(dataDirectoryOverride ?? options.ScraperDataDir);
        var manifestPath = Path.Combine(dataDir, "manifest.json");

        var manifestResult = await ReadJsonAsync<ScraperManifest>(manifestPath, cancellationToken);
        if (!manifestResult.TryGetValue(out var manifest))
            return Result.Failure<IngestionSummary>(manifestResult.TryGetError(out var manifestError) ? manifestError : Error.Failure("Ingestion.Unknown", "Failed to read manifest."));
        var existingFiles = await dbContext.IngestedFiles
            .ToDictionaryAsync(x => x.RelativePath, StringComparer.OrdinalIgnoreCase, cancellationToken);

        // Ingest parent tables (teams, players, games) before dependent tables (shots, pbp).
        var orderedEntries = manifest.Files
            .OrderBy(e => GetDatasetPriority(e.Dataset))
            .ThenBy(e => e.RelativePath, StringComparer.Ordinal)
            .ToList();

        var ingestedCount = 0;
        var skippedCount = 0;
        var totalRecords = 0;

        foreach (var entry in orderedEntries)
        {
            if (existingFiles.TryGetValue(entry.RelativePath, out var existing)
                && string.Equals(existing.Sha256, entry.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                skippedCount++;
                continue;
            }

            var fullPath = Path.Combine(dataDir, entry.RelativePath);
            var ingestResult = entry.Dataset switch
            {
                "teams" => await IngestTeamsAsync(fullPath, cancellationToken),
                "players" => await IngestPlayersAsync(fullPath, cancellationToken),
                "shots" => await IngestShotsAsync(fullPath, cancellationToken),
                "play_types" => await IngestPlayTypesAsync(fullPath, cancellationToken),
                "games" => await IngestGamesAsync(fullPath, cancellationToken),
                "pbp" => await IngestPbpAsync(fullPath, manifest.Season, cancellationToken),
                _ => Result.Success(0)
            };

            if (!ingestResult.TryGetValue(out var upsertedRecords))
                return Result.Failure<IngestionSummary>(ingestResult.TryGetError(out var ingestError) ? ingestError : Error.Failure("Ingestion.Unknown", "Failed to ingest dataset."));

            if (existing is null)
            {
                dbContext.IngestedFiles.Add(new IngestedFileEntity
                {
                    RelativePath = entry.RelativePath,
                    Dataset = entry.Dataset,
                    Season = manifest.Season,
                    Sha256 = entry.Sha256,
                    RecordCount = upsertedRecords,
                    IngestedUtc = DateTime.UtcNow
                });
            }
            else
            {
                existing.Dataset = entry.Dataset;
                existing.Season = manifest.Season;
                existing.Sha256 = entry.Sha256;
                existing.RecordCount = upsertedRecords;
                existing.IngestedUtc = DateTime.UtcNow;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            ingestedCount++;
            totalRecords += upsertedRecords;
        }

        stopwatch.Stop();
        var summary = new IngestionSummary(
            Season: manifest.Season,
            FilesScanned: orderedEntries.Count,
            FilesIngested: ingestedCount,
            FilesSkipped: skippedCount,
            RecordsUpserted: totalRecords,
            Duration: stopwatch.Elapsed);

        logger.LogInformation(
            "NBA ingestion complete for {Season}: {Ingested}/{Scanned} files ingested ({Skipped} unchanged), {Records} records upserted in {DurationMs}ms.",
            summary.Season,
            summary.FilesIngested,
            summary.FilesScanned,
            summary.FilesSkipped,
            summary.RecordsUpserted,
            (long)summary.Duration.TotalMilliseconds);

        return Result.Success(summary);
    }

    private async Task<Result<int>> IngestTeamsAsync(string filePath, CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<TeamsFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file)) return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.Teams", "Failed to read teams."));

        var existing = await dbContext.Teams.ToDictionaryAsync(t => t.TeamId, cancellationToken);
        foreach (var team in file.Teams)
        {
            if (existing.TryGetValue(team.TeamId, out var entity))
            {
                entity.Abbreviation = team.Abbreviation;
                entity.FullName = team.FullName;
                entity.Nickname = team.Nickname;
                entity.City = team.City;
                entity.State = team.State;
                entity.YearFounded = team.YearFounded;
            }
            else
            {
                dbContext.Teams.Add(new TeamEntity
                {
                    TeamId = team.TeamId,
                    Abbreviation = team.Abbreviation,
                    FullName = team.FullName,
                    Nickname = team.Nickname,
                    City = team.City,
                    State = team.State,
                    YearFounded = team.YearFounded
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(file.Teams.Count);
    }

    private async Task<Result<int>> IngestPlayersAsync(string filePath, CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<PlayersFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file)) return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.Players", "Failed to read players."));

        var existing = await dbContext.Players.ToDictionaryAsync(p => p.PlayerId, cancellationToken);
        foreach (var player in file.Players)
        {
            if (existing.TryGetValue(player.PlayerId, out var entity))
            {
                entity.FullName = player.FullName;
                entity.TeamId = player.TeamId;
                entity.TeamAbbreviation = player.TeamAbbreviation;
                entity.IsActive = player.IsActive;
                entity.FromYear = player.FromYear;
                entity.ToYear = player.ToYear;
            }
            else
            {
                dbContext.Players.Add(new PlayerEntity
                {
                    PlayerId = player.PlayerId,
                    FullName = player.FullName,
                    TeamId = player.TeamId,
                    TeamAbbreviation = player.TeamAbbreviation,
                    IsActive = player.IsActive,
                    FromYear = player.FromYear,
                    ToYear = player.ToYear
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(file.Players.Count);
    }

    private async Task<Result<int>> IngestShotsAsync(string filePath, CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<ShotsFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file)) return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.Shots", "Failed to read shots."));
        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.Shots
            .Where(s => s.Season == file.Season && s.TeamId == file.TeamId)
            .ExecuteDeleteAsync(cancellationToken);

        var deduplicated = file.Shots
            .GroupBy(s => (s.GameId, s.GameEventId))
            .Select(g => g.First())
            .Select(s => new ShotEntity
            {
                Season = file.Season,
                GameId = s.GameId,
                GameEventId = s.GameEventId,
                GameDate = s.GameDate,
                PlayerId = s.PlayerId,
                PlayerName = s.PlayerName,
                TeamId = s.TeamId,
                Period = s.Period,
                MinutesRemaining = s.MinutesRemaining,
                SecondsRemaining = s.SecondsRemaining,
                ActionType = s.ActionType,
                ShotType = s.ShotType,
                ShotZoneBasic = s.ShotZoneBasic,
                ShotZoneArea = s.ShotZoneArea,
                ShotZoneRange = s.ShotZoneRange,
                ShotDistance = s.ShotDistance,
                LocX = s.LocX,
                LocY = s.LocY,
                Made = s.Made
            })
            .ToList();

        await dbContext.Shots.AddRangeAsync(deduplicated, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return Result.Success(deduplicated.Count);
    }

    private async Task<Result<int>> IngestPlayTypesAsync(string filePath, CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<PlayTypesFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file)) return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.PlayTypes", "Failed to read play types."));
        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.PlayTypeStats
            .Where(p => p.Season == file.Season && p.SeasonType == file.SeasonType)
            .ExecuteDeleteAsync(cancellationToken);

        var entities = file.PlayTypes.Select(r => new PlayTypeStatEntity
        {
            Season = file.Season,
            SeasonType = file.SeasonType,
            EntityType = r.EntityType,
            TeamId = r.TeamId,
            TeamAbbreviation = r.TeamAbbreviation,
            TeamName = r.TeamName,
            PlayerId = r.PlayerId,
            PlayerName = r.PlayerName,
            PlayType = r.PlayType,
            TypeGrouping = r.TypeGrouping,
            GamesPlayed = r.GamesPlayed,
            PossessionsPerGame = r.PossessionsPerGame,
            FrequencyPct = r.FrequencyPct,
            PointsPerPossession = r.PointsPerPossession,
            FgPct = r.FgPct,
            EfgPct = r.EfgPct,
            PointsPerGame = r.PointsPerGame,
            Percentile = r.Percentile
        }).ToList();

        await dbContext.PlayTypeStats.AddRangeAsync(entities, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return Result.Success(entities.Count);
    }

    private async Task<Result<int>> IngestGamesAsync(string filePath, CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<GamesFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file)) return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.Games", "Failed to read games."));
        var existing = await dbContext.Games.ToDictionaryAsync(g => g.GameId, cancellationToken);

        foreach (var game in file.Games)
        {
            if (existing.TryGetValue(game.GameId, out var entity))
            {
                entity.Season = file.Season;
                entity.SeasonType = file.SeasonType;
                entity.GameDate = game.GameDate;
                entity.HomeTeamId = game.HomeTeamId;
                entity.HomeTeamAbbreviation = game.HomeTeamAbbreviation;
                entity.HomeScore = game.HomeScore;
                entity.AwayTeamId = game.AwayTeamId;
                entity.AwayTeamAbbreviation = game.AwayTeamAbbreviation;
                entity.AwayScore = game.AwayScore;
            }
            else
            {
                dbContext.Games.Add(new GameEntity
                {
                    GameId = game.GameId,
                    Season = file.Season,
                    SeasonType = file.SeasonType,
                    GameDate = game.GameDate,
                    HomeTeamId = game.HomeTeamId,
                    HomeTeamAbbreviation = game.HomeTeamAbbreviation,
                    HomeScore = game.HomeScore,
                    AwayTeamId = game.AwayTeamId,
                    AwayTeamAbbreviation = game.AwayTeamAbbreviation,
                    AwayScore = game.AwayScore
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(file.Games.Count);
    }

    private async Task<Result<int>> IngestPbpAsync(
        string filePath,
        string season,
        CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<PbpFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file)) return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.Pbp", "Failed to read PBP."));
        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var gameExists = await dbContext.Games.AnyAsync(g => g.GameId == file.GameId, cancellationToken);
        if (!gameExists)
        {
            dbContext.Games.Add(new GameEntity
            {
                GameId = file.GameId,
                Season = season,
                SeasonType = "Regular Season",
                GameDate = file.GameDate,
                HomeTeamAbbreviation = file.HomeTeamAbbreviation,
                AwayTeamAbbreviation = file.AwayTeamAbbreviation
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await dbContext.PlayByPlayEvents
            .Where(e => e.GameId == file.GameId)
            .ExecuteDeleteAsync(cancellationToken);

        var events = file.Events
            .GroupBy(e => e.ActionNumber)
            .Select(g => g.First())
            .Select(e => new PlayByPlayEventEntity
            {
                GameId = file.GameId,
                ActionNumber = e.ActionNumber,
                Period = e.Period,
                Clock = e.Clock,
                SecondsRemaining = e.SecondsRemaining,
                TeamId = e.TeamId,
                TeamAbbreviation = e.TeamAbbreviation,
                PlayerId = e.PlayerId,
                PlayerName = e.PlayerName,
                ActionType = e.ActionType,
                SubType = e.SubType,
                Description = e.Description,
                ScoreHome = e.ScoreHome,
                ScoreAway = e.ScoreAway,
                ScoreMargin = e.ScoreMargin,
                IsFieldGoal = e.IsFieldGoal,
                ShotResult = e.ShotResult,
                XLegacy = e.XLegacy,
                YLegacy = e.YLegacy,
                IsClutch = e.IsClutch
            })
            .ToList();

        await dbContext.PlayByPlayEvents.AddRangeAsync(events, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return Result.Success(events.Count);
    }

    private static int GetDatasetPriority(string dataset) => dataset switch
    {
        "teams" => 1,
        "players" => 2,
        "games" => 3,
        "play_types" => 4,
        "shots" => 5,
        "pbp" => 6,
        _ => 99
    };

    private static async Task<Result<T>> ReadJsonAsync<T>(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return Result.Failure<T>(
                Error.NotFound("Ingestion.FileNotFound", $"Expected scraper file not found: '{path}'."));
        }

        try
        {
            await using var stream = File.OpenRead(path);
            var payload = await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, cancellationToken);
            if (payload is null)
            {
                return Result.Failure<T>(
                    Error.BadRequest("Ingestion.EmptyPayload", $"JSON payload was empty: '{path}'."));
            }

            return Result.Success(payload);
        }
        catch (JsonException ex)
        {
            return Result.Failure<T>(
                Error.BadRequest("Ingestion.InvalidJson", $"Invalid JSON in '{path}': {ex.Message}"));
        }
    }
}
