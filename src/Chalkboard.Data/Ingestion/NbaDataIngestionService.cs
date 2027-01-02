using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chalkboard.Data.Ingestion;

public sealed class NbaDataIngestionService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    IngestionOptions options,
    TeamDnaService teamDnaService,
    AdminDiagnosticsService diagnostics,
    ILogger<NbaDataIngestionService> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Result<IngestionSummary>> IngestAsync(
        string? dataDirectoryOverride = null,
        bool force = false,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var dataDir = Path.GetFullPath(dataDirectoryOverride ?? options.ScraperDataDir);

        // Prefer the latest season subdirectory (e.g. 2026-27/manifest.json) when present
        // alongside root manifest.json, so Refresh Data ingests the active season quickly.
        var manifestDirs = new List<(string Dir, string KeyPrefix)>();
        if (Directory.Exists(dataDir))
        {
            var latestSeasonDir = Directory.GetDirectories(dataDir)
                .Select(d => (Path: d, Name: Path.GetFileName(d)))
                .Where(x => x.Name.Length == 7 && x.Name[4] == '-'
                            && File.Exists(Path.Combine(x.Path, "manifest.json")))
                .OrderByDescending(x => x.Name, StringComparer.Ordinal)
                .FirstOrDefault();

            if (!string.IsNullOrEmpty(latestSeasonDir.Path))
            {
                manifestDirs.Add((latestSeasonDir.Path, latestSeasonDir.Name + "/"));
            }
        }

        if (manifestDirs.Count == 0 && File.Exists(Path.Combine(dataDir, "manifest.json")))
        {
            manifestDirs.Add((dataDir, string.Empty));
        }

        if (manifestDirs.Count == 0)
        {
            return Result.Failure<IngestionSummary>(
                Error.NotFound("Ingestion.FileNotFound", $"Expected scraper file not found: '{Path.Combine(dataDir, "manifest.json")}'."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var existingFiles = await dbContext.IngestedFiles
            .ToDictionaryAsync(x => x.RelativePath, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var filesScanned = 0;
        var ingestedCount = 0;
        var skippedCount = 0;
        var totalRecords = 0;
        var latestSeason = string.Empty;

        foreach (var (dir, keyPrefix) in manifestDirs)
        {
            var manifestPath = Path.Combine(dir, "manifest.json");
            var manifestResult = await ReadJsonAsync<ScraperManifest>(manifestPath, cancellationToken);
            if (!manifestResult.TryGetValue(out var manifest))
                return Result.Failure<IngestionSummary>(manifestResult.TryGetError(out var manifestError) ? manifestError : Error.Failure("Ingestion.Unknown", "Failed to read manifest."));

            latestSeason = manifest.Season;

            // Ingest parent tables (teams, players, games) before dependent tables (shots, pbp).
            var orderedEntries = manifest.Files
                .OrderBy(e => GetDatasetPriority(e.Dataset))
                .ThenBy(e => e.RelativePath, StringComparer.Ordinal)
                .ToList();

            filesScanned += orderedEntries.Count;

            foreach (var entry in orderedEntries)
            {
                var trackedKey = string.IsNullOrEmpty(keyPrefix)
                    ? entry.RelativePath
                    : $"{keyPrefix}{entry.RelativePath}";

                if (!force
                    && ((existingFiles.TryGetValue(trackedKey, out var existing)
                         && string.Equals(existing.Sha256, entry.Sha256, StringComparison.OrdinalIgnoreCase))
                        || (existingFiles.TryGetValue(entry.RelativePath, out var legacyExisting)
                            && string.Equals(legacyExisting.Sha256, entry.Sha256, StringComparison.OrdinalIgnoreCase))))
                {
                    skippedCount++;
                    continue;
                }

                existingFiles.TryGetValue(trackedKey, out existing);

                var fullPath = Path.Combine(dir, entry.RelativePath);
                var ingestResult = entry.Dataset switch
                {
                    "teams" => await IngestTeamsAsync(dbContext, fullPath, cancellationToken),
                    "players" => await IngestPlayersAsync(dbContext, fullPath, cancellationToken),
                    "shots" => await IngestShotsAsync(dbContext, fullPath, cancellationToken),
                    "play_types" => await IngestPlayTypesAsync(dbContext, fullPath, cancellationToken),
                    "games" => await IngestGamesAsync(dbContext, fullPath, cancellationToken),
                    "pbp" => await IngestPbpAsync(dbContext, fullPath, manifest.Season, cancellationToken),
                    "player_season_stats" => await IngestPlayerSeasonStatsAsync(dbContext, fullPath, cancellationToken),
                    "player_game_logs" => await IngestPlayerGameLogsAsync(dbContext, fullPath, cancellationToken),
                    "schedule" => await IngestScheduleAsync(dbContext, fullPath, cancellationToken),
                    "injuries" => await IngestInjuriesAsync(dbContext, fullPath, cancellationToken),
                    "player_passing_stats" => await IngestPlayerPassingStatsAsync(dbContext, fullPath, cancellationToken),
                    "team_dna" => await IngestTeamDnaStatsAsync(dbContext, fullPath, cancellationToken),
                    "highlights" => await IngestHighlightsAsync(dbContext, fullPath, cancellationToken),
                    _ => Result.Success(0)
                };

                if (!ingestResult.TryGetValue(out var upsertedRecords))
                    return Result.Failure<IngestionSummary>(ingestResult.TryGetError(out var ingestError) ? ingestError : Error.Failure("Ingestion.Unknown", "Failed to ingest dataset."));

                if (existing is null)
                {
                    var added = new IngestedFileEntity
                    {
                        RelativePath = trackedKey,
                        Dataset = entry.Dataset,
                        Season = manifest.Season,
                        Sha256 = entry.Sha256,
                        RecordCount = upsertedRecords,
                        IngestedUtc = DateTime.UtcNow
                    };
                    dbContext.IngestedFiles.Add(added);
                    existingFiles[trackedKey] = added;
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
        }

        try
        {
            var synced = await teamDnaService.SyncNearTermPredictionsAsync(
                SportKind.Nba, horizonDays: 2, cancellationToken: cancellationToken);
            if (synced > 0)
            {
                logger.LogInformation("Auto-synced {Count} near-term NBA pre-game prediction snapshots.", synced);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Post-ingest NBA near-term prediction snapshot sync failed.");
        }

        await diagnostics.TryRefreshMaterializedViewSafeAsync("NbaIngest", cancellationToken);

        stopwatch.Stop();
        var summary = new IngestionSummary(
            Season: latestSeason,
            FilesScanned: filesScanned,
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

    private async Task<Result<int>> IngestTeamsAsync(ChalkboardDbContext dbContext, string filePath, CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<TeamsFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file)) return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.Teams", "Failed to read teams."));

        var existing = await dbContext.Teams.ToDictionaryAsync(t => t.TeamId, cancellationToken);
        foreach (var team in file.Teams)
        {
            var logoUrl = TeamLogoUrls.ForNba(team.TeamId, team.Abbreviation, team.LogoUrl);
            if (existing.TryGetValue(team.TeamId, out var entity))
            {
                entity.Abbreviation = team.Abbreviation;
                entity.FullName = team.FullName;
                entity.Nickname = team.Nickname;
                entity.City = team.City;
                entity.State = team.State;
                entity.YearFounded = team.YearFounded;
                entity.LogoUrl = logoUrl;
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
                    YearFounded = team.YearFounded,
                    LogoUrl = logoUrl
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(file.Teams.Count);
    }

    private async Task<Result<int>> IngestPlayersAsync(ChalkboardDbContext dbContext, string filePath, CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<PlayersFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file)) return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.Players", "Failed to read players."));

        var existing = await dbContext.Players.ToDictionaryAsync(p => p.PlayerId, cancellationToken);
        var incomingIds = file.Players.Select(p => p.PlayerId).ToHashSet();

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

        // On full-league roster syncs, deactivate stale player IDs (e.g. legacy stats.nba.com IDs).
        if (file.Players.Count >= 100)
        {
            foreach (var entity in existing.Values)
            {
                if (entity.IsActive && !incomingIds.Contains(entity.PlayerId))
                {
                    entity.IsActive = false;
                }
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(file.Players.Count);
    }

    private async Task<Result<int>> IngestShotsAsync(ChalkboardDbContext dbContext, string filePath, CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<ShotsFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file)) return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.Shots", "Failed to read shots."));
        if (file.Shots.Count == 0
            && await dbContext.Shots.AnyAsync(s => s.Season == file.Season && s.TeamId == file.TeamId, cancellationToken))
        {
            logger.LogWarning("Skipping empty shots file for {Team} ({Season}) to preserve existing rows.", file.TeamAbbreviation, file.Season);
            return Result.Success(0);
        }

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

    private async Task<Result<int>> IngestPlayTypesAsync(ChalkboardDbContext dbContext, string filePath, CancellationToken cancellationToken)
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

    private async Task<Result<int>> IngestGamesAsync(ChalkboardDbContext dbContext, string filePath, CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<GamesFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file)) return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.Games", "Failed to read games."));

        if (file.Games.Count == 0
            && await dbContext.Games.AnyAsync(g => g.Season == file.Season && g.SeasonType == file.SeasonType, cancellationToken))
        {
            return Result.Failure<int>(Error.Failure("Ingestion.EmptyGames", $"Refusing to overwrite existing {file.Season} games with an empty games.json."));
        }

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        if (file.Games.Count > 0)
        {
            var incomingIds = file.Games.Select(g => g.GameId).ToHashSet(StringComparer.Ordinal);
            var staleIds = await dbContext.Games
                .Where(g => g.Season == file.Season && g.SeasonType == file.SeasonType)
                .Select(g => g.GameId)
                .ToListAsync(cancellationToken);

            staleIds = staleIds.Where(id => !incomingIds.Contains(id)).ToList();
            if (staleIds.Count > 0)
            {
                await dbContext.PlayByPlayEvents
                    .Where(e => staleIds.Contains(e.GameId))
                    .ExecuteDeleteAsync(cancellationToken);

                await dbContext.Games
                    .Where(g => staleIds.Contains(g.GameId))
                    .ExecuteDeleteAsync(cancellationToken);
            }
        }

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
        await tx.CommitAsync(cancellationToken);
        return Result.Success(file.Games.Count);
    }

    private async Task<Result<int>> IngestPbpAsync(
        ChalkboardDbContext dbContext,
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

    private async Task<Result<int>> IngestPlayerSeasonStatsAsync(
        ChalkboardDbContext dbContext,
        string filePath,
        CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<PlayerSeasonStatsFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file))
            return Result.Failure<int>(read.TryGetError(out var err)
                ? err
                : Error.Failure("Ingestion.PlayerSeasonStats", "Failed to read player season stats."));

        if (file.Players.Count == 0
            && await dbContext.PlayerSeasonStats.AnyAsync(x => x.Season == file.Season && x.SeasonType == file.SeasonType, cancellationToken))
        {
            return Result.Failure<int>(Error.Failure("Ingestion.EmptyPlayerStats", $"Refusing to overwrite existing {file.Season} player season stats with an empty file."));
        }

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.PlayerSeasonStats
            .Where(x => x.Season == file.Season && x.SeasonType == file.SeasonType)
            .ExecuteDeleteAsync(cancellationToken);

        var entities = file.Players
            .GroupBy(p => p.PlayerId)
            .Select(g => g.First())
            .Select(p => new PlayerSeasonStatEntity
            {
                Season = file.Season,
                SeasonType = file.SeasonType,
                PlayerId = p.PlayerId,
                PlayerName = p.PlayerName,
                TeamId = p.TeamId,
                TeamAbbreviation = p.TeamAbbreviation,
                Age = p.Age,
                GamesPlayed = p.GamesPlayed,
                Wins = p.Wins,
                Losses = p.Losses,
                WinPct = p.WinPct,
                MinutesPerGame = p.MinutesPerGame,
                Fgm = p.Fgm,
                Fga = p.Fga,
                FgPct = p.FgPct,
                Fg3m = p.Fg3m,
                Fg3a = p.Fg3a,
                Fg3Pct = p.Fg3Pct,
                Ftm = p.Ftm,
                Fta = p.Fta,
                FtPct = p.FtPct,
                Oreb = p.Oreb,
                Dreb = p.Dreb,
                Reb = p.Reb,
                Ast = p.Ast,
                Tov = p.Tov,
                Stl = p.Stl,
                Blk = p.Blk,
                Pf = p.Pf,
                Pts = p.Pts,
                PlusMinus = p.PlusMinus,
                DoubleDoubles = p.DoubleDoubles,
                TripleDoubles = p.TripleDoubles,
                OffRating = p.OffRating,
                DefRating = p.DefRating,
                NetRating = p.NetRating,
                AstPct = p.AstPct,
                AstToRatio = p.AstToRatio,
                RebPct = p.RebPct,
                EfgPct = p.EfgPct,
                TsPct = p.TsPct,
                UsgPct = p.UsgPct,
                Pace = p.Pace,
                Pie = p.Pie,
                ClutchGp = p.ClutchGp,
                ClutchMin = p.ClutchMin,
                ClutchPts = p.ClutchPts,
                ClutchFgPct = p.ClutchFgPct,
                ClutchFg3Pct = p.ClutchFg3Pct,
                ClutchPlusMinus = p.ClutchPlusMinus,
                Height = p.Height,
                Weight = p.Weight,
                College = p.College,
                Country = p.Country,
                DraftYear = p.DraftYear,
                DraftRound = p.DraftRound,
                DraftNumber = p.DraftNumber
            })
            .ToList();

        await dbContext.PlayerSeasonStats.AddRangeAsync(entities, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return Result.Success(entities.Count);
    }

    private async Task<Result<int>> IngestPlayerGameLogsAsync(
        ChalkboardDbContext dbContext,
        string filePath,
        CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<PlayerGameLogsFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file))
            return Result.Failure<int>(read.TryGetError(out var err)
                ? err
                : Error.Failure("Ingestion.PlayerGameLogs", "Failed to read player game logs."));

        if (file.Logs.Count == 0
            && await dbContext.PlayerGameLogs.AnyAsync(x => x.Season == file.Season && x.SeasonType == file.SeasonType, cancellationToken))
        {
            return Result.Failure<int>(Error.Failure("Ingestion.EmptyPlayerLogs", $"Refusing to overwrite existing {file.Season} player game logs with an empty file."));
        }

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.PlayerGameLogs
            .Where(x => x.Season == file.Season && x.SeasonType == file.SeasonType)
            .ExecuteDeleteAsync(cancellationToken);

        var entities = file.Logs
            .GroupBy(l => (l.GameId, l.PlayerId))
            .Select(g => g.First())
            .Select(l => new PlayerGameLogEntity
            {
                Season = file.Season,
                SeasonType = file.SeasonType,
                GameId = l.GameId,
                GameDate = l.GameDate,
                Matchup = l.Matchup,
                WinLoss = l.WinLoss,
                PlayerId = l.PlayerId,
                PlayerName = l.PlayerName,
                TeamId = l.TeamId,
                TeamAbbreviation = l.TeamAbbreviation,
                Minutes = l.Minutes,
                Fgm = l.Fgm,
                Fga = l.Fga,
                Fg3m = l.Fg3m,
                Fg3a = l.Fg3a,
                Ftm = l.Ftm,
                Fta = l.Fta,
                Oreb = l.Oreb,
                Dreb = l.Dreb,
                Reb = l.Reb,
                Ast = l.Ast,
                Tov = l.Tov,
                Stl = l.Stl,
                Blk = l.Blk,
                Pf = l.Pf,
                Pts = l.Pts,
                PlusMinus = l.PlusMinus
            })
            .ToList();

        await dbContext.PlayerGameLogs.AddRangeAsync(entities, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return Result.Success(entities.Count);
    }

    private async Task<Result<int>> IngestScheduleAsync(
        ChalkboardDbContext dbContext,
        string filePath,
        CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<ScheduleFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file))
            return Result.Failure<int>(read.TryGetError(out var err)
                ? err
                : Error.Failure("Ingestion.Schedule", "Failed to read schedule."));

        if (file.Games.Count == 0
            && await dbContext.ScheduledGames.AnyAsync(x => x.Season == file.Season, cancellationToken))
        {
            return Result.Failure<int>(Error.Failure("Ingestion.EmptySchedule", $"Refusing to overwrite existing {file.Season} schedule with an empty schedule.json."));
        }

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.ScheduledGames
            .Where(x => x.Season == file.Season)
            .ExecuteDeleteAsync(cancellationToken);

        var entities = file.Games
            .GroupBy(g => g.GameId)
            .Select(g => g.First())
            .Select(g => new ScheduledGameEntity
            {
                GameId = g.GameId,
                Season = file.Season,
                GameDate = g.GameDate,
                GameTimeUtc = g.GameTimeUtc,
                GameStatus = g.GameStatus,
                StatusText = g.StatusText,
                HomeTeamId = g.HomeTeamId,
                HomeTeamAbbreviation = g.HomeTeamAbbreviation,
                AwayTeamId = g.AwayTeamId,
                AwayTeamAbbreviation = g.AwayTeamAbbreviation,
                ArenaName = g.ArenaName,
                ArenaCity = g.ArenaCity,
                Broadcaster = g.Broadcaster
            })
            .ToList();

        await dbContext.ScheduledGames.AddRangeAsync(entities, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return Result.Success(entities.Count);
    }

    private async Task<Result<int>> IngestInjuriesAsync(
        ChalkboardDbContext dbContext,
        string filePath,
        CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<InjuriesFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file))
            return Result.Failure<int>(read.TryGetError(out var err)
                ? err
                : Error.Failure("Ingestion.Injuries", "Failed to read injuries."));

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.PlayerInjuries
            .Where(x => x.Season == file.Season)
            .ExecuteDeleteAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var entities = file.Injuries
            .GroupBy(i => (i.TeamAbbreviation.ToUpperInvariant(), i.PlayerName.Trim().ToLowerInvariant()))
            .Select(g => g.First())
            .Select(i => new PlayerInjuryEntity
            {
                InjuryId = i.InjuryId,
                Season = file.Season,
                TeamAbbreviation = i.TeamAbbreviation.Trim().ToUpperInvariant(),
                TeamName = i.TeamName,
                PlayerName = i.PlayerName.Trim(),
                Position = i.Position,
                Status = i.Status,
                InjuryType = i.InjuryType,
                ReturnDate = i.ReturnDate,
                ShortComment = i.ShortComment,
                UpdatedUtc = i.UpdatedUtc ?? file.FetchedUtc,
                IngestedUtc = now
            })
            .ToList();

        await dbContext.PlayerInjuries.AddRangeAsync(entities, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return Result.Success(entities.Count);
    }

    private async Task<Result<int>> IngestPlayerPassingStatsAsync(ChalkboardDbContext dbContext, string path, CancellationToken cancellationToken)
    {
        var fileRes = await ReadJsonAsync<PlayerPassingStatsFile>(path, cancellationToken);
        if (!fileRes.TryGetValue(out var file))
        {
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("Ingestion.PassingFailed", "Failed to read passing stats file."));
        }

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.PlayerPassingStats
            .Where(p => p.Season == file.Season && p.SeasonType == file.SeasonType)
            .ExecuteDeleteAsync(cancellationToken);

        var entities = file.Players
            .GroupBy(p => p.PlayerId)
            .Select(g => g.First())
            .Select(p => new PlayerPassingStatEntity
            {
                Season = file.Season,
                SeasonType = file.SeasonType,
                PlayerId = p.PlayerId,
                PlayerName = p.PlayerName,
                TeamId = p.TeamId,
                TeamAbbreviation = p.TeamAbbreviation,
                GamesPlayed = p.GamesPlayed,
                PassesMade = p.PassesMade,
                PassesReceived = p.PassesReceived,
                Ast = p.Ast,
                SecondaryAst = p.SecondaryAst,
                PotentialAst = p.PotentialAst,
                AstPointsCreated = p.AstPointsCreated,
                AstAdj = p.AstAdj,
                AstToPassPct = p.AstToPassPct,
                AstToPassPctAdj = p.AstToPassPctAdj
            })
            .ToList();

        await dbContext.PlayerPassingStats.AddRangeAsync(entities, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return Result.Success(entities.Count);
    }

    private async Task<Result<int>> IngestTeamDnaStatsAsync(
        ChalkboardDbContext dbContext,
        string filePath,
        CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<TeamDnaStatsFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file))
            return Result.Failure<int>(read.TryGetError(out var err)
                ? err
                : Error.Failure("Ingestion.TeamDna", "Failed to read team DNA stats."));

        if (file.Teams.Count == 0
            && await dbContext.NbaTeamDnaStats.AnyAsync(x => x.Season == file.Season && x.SeasonType == file.SeasonType, cancellationToken))
        {
            return Result.Failure<int>(Error.Failure("Ingestion.EmptyTeamDna", $"Refusing to overwrite existing {file.Season} Team DNA stats with an empty team_dna.json."));
        }

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.NbaTeamDnaStats
            .Where(x => x.Season == file.Season && x.SeasonType == file.SeasonType)
            .ExecuteDeleteAsync(cancellationToken);

        var entities = file.Teams
            .GroupBy(t => t.TeamAbbreviation.ToUpperInvariant())
            .Select(g => g.First())
            .Select(t => new NbaTeamDnaStatEntity
            {
                Season = file.Season,
                SeasonType = file.SeasonType,
                TeamId = t.TeamId,
                TeamAbbreviation = t.TeamAbbreviation.ToUpperInvariant(),
                TeamName = t.TeamName,
                GamesPlayed = t.GamesPlayed,
                Wins = t.Wins,
                Losses = t.Losses,
                OffRating = t.OffRating,
                DefRating = t.DefRating,
                NetRating = t.NetRating,
                Pace = t.Pace,
                EfgPct = t.EfgPct,
                TsPct = t.TsPct,
                AstPct = t.AstPct,
                OrebPct = t.OrebPct,
                DrebPct = t.DrebPct,
                TovPct = t.TovPct,
                PtsPerGame = t.PtsPerGame,
                Fg3aRatePct = t.Fg3aRatePct,
                Fg3Pct = t.Fg3Pct,
                FtRatePct = t.FtRatePct,
                StlPerGame = t.StlPerGame,
                BlkPerGame = t.BlkPerGame,
                OppPtsPerGame = t.OppPtsPerGame,
                OppEfgPct = t.OppEfgPct,
                OppFg3aRatePct = t.OppFg3aRatePct,
                OppFg3Pct = t.OppFg3Pct,
                OppFtRatePct = t.OppFtRatePct,
                OppTovPerGame = t.OppTovPerGame,
                OppOrebPerGame = t.OppOrebPerGame,
                OffRimFreqPct = t.OffRimFreqPct,
                OffRimFgPct = t.OffRimFgPct,
                OffPaintNonRaFreqPct = t.OffPaintNonRaFreqPct,
                OffPaintNonRaFgPct = t.OffPaintNonRaFgPct,
                OffMidFreqPct = t.OffMidFreqPct,
                OffMidFgPct = t.OffMidFgPct,
                OffCorner3FreqPct = t.OffCorner3FreqPct,
                OffCorner3FgPct = t.OffCorner3FgPct,
                OffAtb3FreqPct = t.OffAtb3FreqPct,
                OffAtb3FgPct = t.OffAtb3FgPct,
                OppRimFreqPct = t.OppRimFreqPct,
                OppRimFgPct = t.OppRimFgPct,
                OppPaintNonRaFreqPct = t.OppPaintNonRaFreqPct,
                OppPaintNonRaFgPct = t.OppPaintNonRaFgPct,
                OppMidFreqPct = t.OppMidFreqPct,
                OppMidFgPct = t.OppMidFgPct,
                OppCorner3FreqPct = t.OppCorner3FreqPct,
                OppCorner3FgPct = t.OppCorner3FgPct,
                OppAtb3FreqPct = t.OppAtb3FreqPct,
                OppAtb3FgPct = t.OppAtb3FgPct
            })
            .ToList();

        await dbContext.NbaTeamDnaStats.AddRangeAsync(entities, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return Result.Success(entities.Count);
    }

    private async Task<Result<int>> IngestHighlightsAsync(
        ChalkboardDbContext dbContext,
        string filePath,
        CancellationToken cancellationToken)
    {
        var read = await ReadJsonAsync<HighlightsFile>(filePath, cancellationToken);
        if (!read.TryGetValue(out var file))
            return Result.Failure<int>(read.TryGetError(out var err) ? err : Error.Failure("Ingestion.Highlights", "Failed to read highlights."));

        if (file.Highlights.Count == 0)
            return Result.Success(0);

        var games = await dbContext.Games.ToListAsync(cancellationToken);
        if (games.Count == 0)
            return Result.Success(0);

        var parsedGames = games
            .Select(g => (
                Entity: g,
                HasDate: DateOnly.TryParseExact(g.GameDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d),
                Date: d))
            .Where(x => x.HasDate)
            .ToList();

        var updatedCount = 0;
        foreach (var h in file.Highlights)
        {
            if (string.IsNullOrWhiteSpace(h.Url)
                || string.IsNullOrWhiteSpace(h.AwayTeamAbbreviation)
                || string.IsNullOrWhiteSpace(h.HomeTeamAbbreviation)
                || !DateOnly.TryParseExact(h.GameDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var hlDate))
            {
                continue;
            }

            var match = parsedGames
                .Where(g =>
                    string.Equals(g.Entity.AwayTeamAbbreviation, h.AwayTeamAbbreviation, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(g.Entity.HomeTeamAbbreviation, h.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase)
                    && Math.Abs(g.Date.DayNumber - hlDate.DayNumber) <= 1)
                .OrderBy(g => Math.Abs(g.Date.DayNumber - hlDate.DayNumber))
                .Select(g => g.Entity)
                .FirstOrDefault();

            if (match is null)
                continue;

            var url = h.Url.Trim();
            if (url.Length > 256) url = url[..256];
            var title = (h.Title ?? string.Empty).Trim();
            if (title.Length > 200) title = title[..200];

            if (!string.Equals(match.HighlightVideoUrl, url, StringComparison.Ordinal)
                || !string.Equals(match.HighlightVideoTitle, title, StringComparison.Ordinal))
            {
                match.HighlightVideoUrl = url;
                match.HighlightVideoTitle = string.IsNullOrWhiteSpace(title) ? null : title;
                updatedCount++;
            }
        }

        if (updatedCount > 0)
            await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(updatedCount);
    }

    private static int GetDatasetPriority(string dataset) => dataset switch
    {
        "teams" => 1,
        "players" => 2,
        "games" => 3,
        "schedule" => 4,
        "injuries" => 5,
        "play_types" => 6,
        "team_dna" => 6,
        "player_season_stats" => 7,
        "player_passing_stats" => 7,
        "shots" => 8,
        "pbp" => 9,
        "player_game_logs" => 10,
        "highlights" => 11,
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
