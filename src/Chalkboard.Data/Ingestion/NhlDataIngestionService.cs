using System.Diagnostics;
using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chalkboard.Data.Ingestion;

public sealed class NhlDataIngestionService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    IngestionOptions options,
    TeamDnaService teamDnaService,
    AdminDiagnosticsService diagnostics,
    ILogger<NhlDataIngestionService> logger)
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
        var dataDir = Path.GetFullPath(dataDirectoryOverride ?? options.NhlScraperDataDir);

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
                manifestDirs.Add((latestSeasonDir.Path, $"nhl/{latestSeasonDir.Name}/"));
            }
        }

        if (manifestDirs.Count == 0 && File.Exists(Path.Combine(dataDir, "manifest.json")))
        {
            manifestDirs.Add((dataDir, "nhl/"));
        }

        if (manifestDirs.Count == 0)
        {
            return Result.Failure<IngestionSummary>(
                Error.NotFound("NhlIngestion.FileNotFound", $"Expected NHL scraper manifest not found under '{dataDir}'."));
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
            {
                return Result.Failure<IngestionSummary>(
                    manifestResult.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Manifest", "Failed to read NHL manifest."));
            }

            latestSeason = manifest.Season;
            var orderedEntries = manifest.Files
                .OrderBy(e => GetDatasetPriority(e.Dataset))
                .ThenBy(e => e.RelativePath, StringComparer.Ordinal)
                .ToList();

            filesScanned += orderedEntries.Count;

            foreach (var entry in orderedEntries)
            {
                var trackedKey = $"{keyPrefix}{entry.RelativePath}";
                if (!force
                    && existingFiles.TryGetValue(trackedKey, out var existing)
                    && string.Equals(existing.Sha256, entry.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    skippedCount++;
                    continue;
                }

                existingFiles.TryGetValue(trackedKey, out existing);
                var fullPath = Path.Combine(dir, entry.RelativePath);

                await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

                var ingestResult = entry.Dataset switch
                {
                    "teams" => await IngestTeamsAsync(dbContext, fullPath, cancellationToken),
                    "nhl_team_stats" => await IngestTeamStatsAsync(dbContext, fullPath, cancellationToken),
                    "players" => await IngestPlayersAsync(dbContext, fullPath, cancellationToken),
                    "schedule" => await IngestGamesAsync(dbContext, fullPath, cancellationToken),
                    "nhl_highlights" => await IngestHighlightsAsync(dbContext, fullPath, cancellationToken),
                    "skater_season_stats" => await IngestSkatersAsync(dbContext, fullPath, cancellationToken),
                    "goalie_season_stats" => await IngestGoaliesAsync(dbContext, fullPath, cancellationToken),
                    "nhl_team_game_logs" => await IngestTeamGameLogsAsync(dbContext, fullPath, cancellationToken),
                    "nhl_skater_game_logs" => await IngestSkaterGameLogsAsync(dbContext, fullPath, cancellationToken),
                    "nhl_goalie_game_logs" => await IngestGoalieGameLogsAsync(dbContext, fullPath, cancellationToken),
                    "nhl_injuries" => await IngestInjuriesAsync(dbContext, fullPath, cancellationToken),
                    "nhl_pbp" => await IngestPbpAsync(dbContext, fullPath, cancellationToken),
                    "nhl_shots" => await IngestShotsAsync(dbContext, fullPath, cancellationToken),
                    "nhl_shifts" => await IngestShiftsAsync(dbContext, fullPath, cancellationToken),
                    "nhl_replays" => await IngestReplaysAsync(dbContext, fullPath, cancellationToken),
                    _ => Result.Success(0)
                };

                if (!ingestResult.TryGetValue(out var upserted))
                {
                    await tx.RollbackAsync(cancellationToken);
                    return Result.Failure<IngestionSummary>(
                        ingestResult.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Dataset", "Failed to ingest NHL dataset."));
                }

                if (existing is null)
                {
                    var added = new IngestedFileEntity
                    {
                        RelativePath = trackedKey,
                        Dataset = entry.Dataset,
                        Season = manifest.Season,
                        Sha256 = entry.Sha256,
                        RecordCount = upserted,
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
                    existing.RecordCount = upserted;
                    existing.IngestedUtc = DateTime.UtcNow;
                }

                await dbContext.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                ingestedCount++;
                totalRecords += upserted;
            }
        }

        try
        {
            var synced = await teamDnaService.SyncNearTermPredictionsAsync(
                SportKind.Nhl, horizonDays: 2, cancellationToken: cancellationToken);
            if (synced > 0)
            {
                logger.LogInformation("Auto-synced {Count} near-term NHL pre-game prediction snapshots.", synced);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Post-ingest NHL near-term prediction snapshot sync failed.");
        }

        await diagnostics.TryRefreshMaterializedViewSafeAsync("NhlIngest", cancellationToken);

        stopwatch.Stop();
        logger.LogInformation(
            "NHL ingestion complete for {Season}: {Ingested}/{Scanned} files ingested ({Skipped} skipped), {Records} records in {DurationMs}ms.",
            latestSeason, ingestedCount, filesScanned, skippedCount, totalRecords, (long)stopwatch.Elapsed.TotalMilliseconds);

        return Result.Success(new IngestionSummary(
            Season: latestSeason,
            FilesScanned: filesScanned,
            FilesIngested: ingestedCount,
            FilesSkipped: skippedCount,
            RecordsUpserted: totalRecords,
            Duration: stopwatch.Elapsed));
    }

    private async Task<Result<int>> IngestTeamsAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlTeamsFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Teams", "Invalid teams.json"));

        var existing = await dbContext.NhlTeams.ToDictionaryAsync(t => t.Abbreviation, StringComparer.OrdinalIgnoreCase, ct);
        foreach (var r in file.Teams)
        {
            if (existing.TryGetValue(r.Abbreviation, out var e))
            {
                ApplyTeam(e, r);
            }
            else
            {
                var added = new NhlTeamEntity { Abbreviation = r.Abbreviation };
                ApplyTeam(added, r);
                dbContext.NhlTeams.Add(added);
                existing[r.Abbreviation] = added;
            }
        }

        return Result.Success(file.Teams.Count);
    }

    private static void ApplyTeam(NhlTeamEntity e, NhlTeamRecord r)
    {
        e.FullName = r.FullName;
        e.Nickname = r.Nickname;
        e.City = r.City;
        e.Conference = r.Conference;
        e.Division = r.Division;
        e.GamesPlayed = r.GamesPlayed;
        e.Wins = r.Wins;
        e.Losses = r.Losses;
        e.OtLosses = r.OtLosses;
        e.Points = r.Points;
        e.PointPct = r.PointPct;
        e.GoalsFor = r.GoalsFor;
        e.GoalsAgainst = r.GoalsAgainst;
        e.GoalDiff = r.GoalDiff;
        e.L10Wins = r.L10Wins;
        e.L10Losses = r.L10Losses;
        e.L10OtLosses = r.L10OtLosses;
        e.StreakCode = r.StreakCode;
        e.StreakCount = r.StreakCount;
        e.ConferenceRank = r.ConferenceRank;
        e.DivisionRank = r.DivisionRank;
        if (r.HomeWins.HasValue) e.HomeWins = r.HomeWins.Value;
        if (r.HomeLosses.HasValue) e.HomeLosses = r.HomeLosses.Value;
        if (r.HomeOtLosses.HasValue) e.HomeOtLosses = r.HomeOtLosses.Value;
        if (r.AwayWins.HasValue) e.AwayWins = r.AwayWins.Value;
        if (r.AwayLosses.HasValue) e.AwayLosses = r.AwayLosses.Value;
        if (r.AwayOtLosses.HasValue) e.AwayOtLosses = r.AwayOtLosses.Value;
        e.LogoUrl = TeamLogoUrls.ForNhl(r.Abbreviation, isDark: false, storedLightUrl: r.LogoUrl);
        e.LogoDarkUrl = TeamLogoUrls.ForNhl(r.Abbreviation, isDark: true, storedDarkUrl: r.LogoDarkUrl);
    }

    private async Task<Result<int>> IngestTeamStatsAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlTeamStatsFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.TeamStats", "Invalid team_stats.json"));

        var existing = await dbContext.NhlTeams.ToDictionaryAsync(t => t.Abbreviation, StringComparer.OrdinalIgnoreCase, ct);
        var updated = 0;
        foreach (var r in file.Teams)
        {
            if (!existing.TryGetValue(r.Abbreviation, out var e)) continue;
            e.HomeWins = r.HomeWins;
            e.HomeLosses = r.HomeLosses;
            e.HomeOtLosses = r.HomeOtLosses;
            e.AwayWins = r.AwayWins;
            e.AwayLosses = r.AwayLosses;
            e.AwayOtLosses = r.AwayOtLosses;
            e.ShotsForPerGame = r.ShotsForPerGame;
            e.ShotsAgainstPerGame = r.ShotsAgainstPerGame;
            e.PowerPlayPct = r.PowerPlayPct;
            e.PenaltyKillPct = r.PenaltyKillPct;
            e.FaceoffWinPct = r.FaceoffWinPct;
            updated++;
        }

        return Result.Success(updated);
    }

    private async Task<Result<int>> IngestPlayersAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlPlayersFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Players", "Invalid players.json"));

        var existing = await dbContext.NhlPlayers.ToDictionaryAsync(p => p.PlayerId, ct);
        foreach (var r in file.Players)
        {
            if (existing.TryGetValue(r.PlayerId, out var e))
            {
                ApplyPlayer(e, r);
            }
            else
            {
                var added = new NhlPlayerEntity { PlayerId = r.PlayerId };
                ApplyPlayer(added, r);
                dbContext.NhlPlayers.Add(added);
                existing[r.PlayerId] = added;
            }
        }

        return Result.Success(file.Players.Count);
    }

    private static void ApplyPlayer(NhlPlayerEntity e, NhlPlayerRecord r)
    {
        e.FullName = r.FullName;
        e.TeamAbbreviation = r.TeamAbbreviation;
        e.Position = r.Position;
        e.SweaterNumber = r.SweaterNumber;
        e.ShootsCatches = r.ShootsCatches;
        e.HeightIn = r.HeightIn;
        e.WeightLb = r.WeightLb;
        e.BirthCountry = r.BirthCountry;
        e.HeadshotUrl = r.HeadshotUrl;
    }

    private async Task<Result<int>> IngestGamesAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlScheduleFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Schedule", "Invalid schedule.json"));

        var existing = await dbContext.NhlGames.ToDictionaryAsync(g => g.GameId, ct);
        foreach (var r in file.Games)
        {
            if (existing.TryGetValue(r.GameId, out var e))
            {
                ApplyGame(e, r, file.Season);
            }
            else
            {
                var added = new NhlGameEntity { GameId = r.GameId };
                ApplyGame(added, r, file.Season);
                dbContext.NhlGames.Add(added);
                existing[r.GameId] = added;
            }
        }

        return Result.Success(file.Games.Count);
    }

    private static void ApplyGame(NhlGameEntity e, NhlGameRecord r, string season)
    {
        e.Season = season;
        e.GameType = r.GameType;
        e.GameDate = r.GameDate;
        e.GameTimeUtc = r.GameTimeUtc;
        e.GameStatus = r.GameStatus;
        e.StatusText = r.StatusText;
        e.HomeTeamId = r.HomeTeamId;
        e.HomeTeamAbbreviation = r.HomeTeamAbbreviation;
        e.HomeScore = r.HomeScore;
        e.AwayTeamId = r.AwayTeamId;
        e.AwayTeamAbbreviation = r.AwayTeamAbbreviation;
        e.AwayScore = r.AwayScore;
        e.ArenaName = r.ArenaName;
        e.Broadcaster = r.Broadcaster;
        e.LastPeriodType = r.LastPeriodType;
    }

    private async Task<Result<int>> IngestSkatersAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlSkatersFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Skaters", "Invalid skater_season_stats.json"));

        await dbContext.NhlSkaterSeasonStats
            .Where(x => x.Season == file.Season && x.SeasonType == file.SeasonType)
            .ExecuteDeleteAsync(ct);

        foreach (var r in file.Skaters)
        {
            dbContext.NhlSkaterSeasonStats.Add(new NhlSkaterSeasonStatEntity
            {
                Season = file.Season,
                SeasonType = file.SeasonType,
                PlayerId = r.PlayerId,
                PlayerName = r.PlayerName,
                TeamAbbreviation = r.TeamAbbreviation,
                Position = r.Position,
                GamesPlayed = r.GamesPlayed,
                Goals = r.Goals,
                Assists = r.Assists,
                Points = r.Points,
                PlusMinus = r.PlusMinus,
                PenaltyMinutes = r.PenaltyMinutes,
                PowerPlayGoals = r.PowerPlayGoals,
                ShorthandedGoals = r.ShorthandedGoals,
                GameWinningGoals = r.GameWinningGoals,
                OvertimeGoals = r.OvertimeGoals,
                Shots = r.Shots,
                ShootingPct = r.ShootingPct,
                AvgToiSeconds = r.AvgToiSeconds,
                AvgShiftsPerGame = r.AvgShiftsPerGame,
                FaceoffWinPct = r.FaceoffWinPct,
                HeadshotUrl = r.HeadshotUrl
            });
        }

        return Result.Success(file.Skaters.Count);
    }

    private async Task<Result<int>> IngestGoaliesAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlGoaliesFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Goalies", "Invalid goalie_season_stats.json"));

        await dbContext.NhlGoalieSeasonStats
            .Where(x => x.Season == file.Season && x.SeasonType == file.SeasonType)
            .ExecuteDeleteAsync(ct);

        foreach (var r in file.Goalies)
        {
            dbContext.NhlGoalieSeasonStats.Add(new NhlGoalieSeasonStatEntity
            {
                Season = file.Season,
                SeasonType = file.SeasonType,
                PlayerId = r.PlayerId,
                PlayerName = r.PlayerName,
                TeamAbbreviation = r.TeamAbbreviation,
                GamesPlayed = r.GamesPlayed,
                GamesStarted = r.GamesStarted,
                Wins = r.Wins,
                Losses = r.Losses,
                OtLosses = r.OtLosses,
                GoalsAgainstAvg = r.GoalsAgainstAvg,
                SavePct = r.SavePct,
                ShotsAgainst = r.ShotsAgainst,
                Saves = r.Saves,
                GoalsAgainst = r.GoalsAgainst,
                Shutouts = r.Shutouts,
                ToiSeconds = r.ToiSeconds,
                HeadshotUrl = r.HeadshotUrl
            });
        }

        return Result.Success(file.Goalies.Count);
    }

    private async Task<Result<int>> IngestPbpAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlPbpFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Pbp", "Invalid NHL pbp file"));

        await dbContext.NhlPlayByPlayEvents.Where(e => e.GameId == file.GameId).ExecuteDeleteAsync(ct);

        var seen = new HashSet<int>();
        var count = 0;
        foreach (var r in file.Events)
        {
            if (!seen.Add(r.EventId)) continue;
            dbContext.NhlPlayByPlayEvents.Add(new NhlPlayByPlayEventEntity
            {
                GameId = file.GameId,
                EventId = r.EventId,
                Period = r.Period,
                TimeInPeriod = r.TimeInPeriod,
                TimeRemaining = r.TimeRemaining,
                SecondsRemaining = r.SecondsRemaining,
                SituationCode = r.SituationCode,
                TeamId = r.TeamId,
                TeamAbbreviation = r.TeamAbbreviation,
                PlayerId = r.PlayerId,
                PlayerName = r.PlayerName,
                Assist1PlayerId = r.Assist1PlayerId,
                Assist1PlayerName = r.Assist1PlayerName,
                Assist2PlayerId = r.Assist2PlayerId,
                Assist2PlayerName = r.Assist2PlayerName,
                GoalieId = r.GoalieId,
                EventType = r.EventType,
                ShotType = r.ShotType,
                ZoneCode = r.ZoneCode,
                XCoord = r.XCoord,
                YCoord = r.YCoord,
                ScoreHome = r.ScoreHome,
                ScoreAway = r.ScoreAway,
                Description = r.Description,
                HasGoalReplay = r.HasGoalReplay
            });
            count++;
        }

        return Result.Success(count);
    }

    private async Task<Result<int>> IngestShotsAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlShotsFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Shots", "Invalid NHL shots file"));

        await dbContext.NhlShots.Where(s => s.GameId == file.GameId).ExecuteDeleteAsync(ct);

        var seen = new HashSet<int>();
        var count = 0;
        foreach (var r in file.Shots)
        {
            if (!seen.Add(r.EventId)) continue;
            dbContext.NhlShots.Add(new NhlShotEntity
            {
                Season = file.Season,
                GameId = r.GameId,
                EventId = r.EventId,
                GameDate = r.GameDate,
                Period = r.Period,
                TimeInPeriod = r.TimeInPeriod,
                TeamAbbreviation = r.TeamAbbreviation,
                PlayerId = r.PlayerId,
                PlayerName = r.PlayerName,
                GoalieId = r.GoalieId,
                GoalieName = r.GoalieName,
                EventType = r.EventType,
                ShotType = r.ShotType,
                ZoneCode = r.ZoneCode,
                SituationCode = r.SituationCode,
                XCoord = r.XCoord,
                YCoord = r.YCoord,
                IsGoal = r.IsGoal
            });
            count++;
        }

        return Result.Success(count);
    }

    private async Task<Result<int>> IngestShiftsAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlShiftsFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Shifts", "Invalid NHL shifts file"));

        await dbContext.NhlShifts.Where(s => s.GameId == file.GameId).ExecuteDeleteAsync(ct);

        foreach (var r in file.Shifts)
        {
            dbContext.NhlShifts.Add(new NhlShiftEntity
            {
                GameId = r.GameId,
                PlayerId = r.PlayerId,
                PlayerName = r.PlayerName,
                TeamAbbreviation = r.TeamAbbreviation,
                Period = r.Period,
                ShiftNumber = r.ShiftNumber,
                StartTime = r.StartTime,
                EndTime = r.EndTime,
                StartSeconds = r.StartSeconds,
                EndSeconds = r.EndSeconds,
                DurationSeconds = r.DurationSeconds
            });
        }

        return Result.Success(file.Shifts.Count);
    }

    private async Task<Result<int>> IngestReplaysAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlReplaysFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Replays", "Invalid NHL replays file"));

        await dbContext.NhlGoalReplays.Where(r => r.GameId == file.GameId).ExecuteDeleteAsync(ct);

        var seen = new HashSet<int>();
        var count = 0;
        foreach (var r in file.Replays)
        {
            if (!seen.Add(r.EventId)) continue;
            dbContext.NhlGoalReplays.Add(new NhlGoalReplayEntity
            {
                Season = file.Season,
                GameId = r.GameId,
                EventId = r.EventId,
                Period = r.Period,
                TimeInPeriod = r.TimeInPeriod,
                TeamAbbreviation = r.TeamAbbreviation,
                ScorerPlayerId = r.ScorerPlayerId,
                ScorerName = r.ScorerName,
                Description = r.Description,
                HomeTeamAbbreviation = r.HomeTeamAbbreviation,
                AwayTeamAbbreviation = r.AwayTeamAbbreviation,
                FrameCount = r.FrameCount,
                FramesJson = r.Frames.GetRawText()
            });
            count++;
        }

        return Result.Success(count);
    }

    private async Task<Result<int>> IngestTeamGameLogsAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlTeamGameLogsFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.TeamGameLogs", "Invalid team_game_logs.json"));

        await dbContext.NhlTeamGameLogs.Where(x => x.Season == file.Season).ExecuteDeleteAsync(ct);

        var seen = new HashSet<(string, string)>();
        var count = 0;
        foreach (var r in file.Logs)
        {
            if (!seen.Add((r.GameId, r.TeamAbbreviation.ToUpperInvariant()))) continue;
            dbContext.NhlTeamGameLogs.Add(new NhlTeamGameLogEntity
            {
                Season = file.Season,
                GameId = r.GameId,
                GameDate = r.GameDate,
                TeamAbbreviation = r.TeamAbbreviation.ToUpperInvariant(),
                OpponentAbbreviation = r.OpponentAbbreviation.ToUpperInvariant(),
                IsHome = r.IsHome,
                GoalsFor = r.GoalsFor,
                GoalsAgainst = r.GoalsAgainst,
                ShotsFor = r.ShotsFor,
                ShotsAgainst = r.ShotsAgainst,
                PpGoals = r.PpGoals,
                PpOpportunities = r.PpOpportunities,
                PkGoalsAgainst = r.PkGoalsAgainst,
                PkTimesShorthanded = r.PkTimesShorthanded,
                FaceoffWinPct = r.FaceoffWinPct,
                Won = r.Won,
                OtLoss = r.OtLoss
            });
            count++;
        }

        return Result.Success(count);
    }

    private async Task<Result<int>> IngestSkaterGameLogsAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlSkaterGameLogsFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.SkaterGameLogs", "Invalid skater_game_logs.json"));

        await dbContext.NhlSkaterGameLogs.Where(x => x.Season == file.Season).ExecuteDeleteAsync(ct);

        var seen = new HashSet<(string, int)>();
        var count = 0;
        foreach (var r in file.Logs)
        {
            if (!seen.Add((r.GameId, r.PlayerId))) continue;
            dbContext.NhlSkaterGameLogs.Add(new NhlSkaterGameLogEntity
            {
                Season = file.Season,
                GameId = r.GameId,
                GameDate = r.GameDate,
                PlayerId = r.PlayerId,
                PlayerName = r.PlayerName,
                TeamAbbreviation = r.TeamAbbreviation.ToUpperInvariant(),
                OpponentAbbreviation = r.OpponentAbbreviation.ToUpperInvariant(),
                IsHome = r.IsHome,
                Position = r.Position,
                Goals = r.Goals,
                Assists = r.Assists,
                Points = r.Points,
                PlusMinus = r.PlusMinus,
                PenaltyMinutes = r.PenaltyMinutes,
                PowerPlayGoals = r.PowerPlayGoals,
                ShorthandedGoals = r.ShorthandedGoals,
                GameWinningGoals = r.GameWinningGoals,
                Shots = r.Shots,
                ToiSeconds = r.ToiSeconds,
                Shifts = r.Shifts,
                FaceoffWinPct = r.FaceoffWinPct,
                Hits = r.Hits,
                BlockedShots = r.BlockedShots
            });
            count++;
        }

        return Result.Success(count);
    }

    private async Task<Result<int>> IngestGoalieGameLogsAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlGoalieGameLogsFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.GoalieGameLogs", "Invalid goalie_game_logs.json"));

        await dbContext.NhlGoalieGameLogs.Where(x => x.Season == file.Season).ExecuteDeleteAsync(ct);

        var seen = new HashSet<(string, int)>();
        var count = 0;
        foreach (var r in file.Logs)
        {
            if (!seen.Add((r.GameId, r.PlayerId))) continue;
            dbContext.NhlGoalieGameLogs.Add(new NhlGoalieGameLogEntity
            {
                Season = file.Season,
                GameId = r.GameId,
                GameDate = r.GameDate,
                PlayerId = r.PlayerId,
                PlayerName = r.PlayerName,
                TeamAbbreviation = r.TeamAbbreviation.ToUpperInvariant(),
                OpponentAbbreviation = r.OpponentAbbreviation.ToUpperInvariant(),
                IsHome = r.IsHome,
                Decision = r.Decision,
                ShotsAgainst = r.ShotsAgainst,
                Saves = r.Saves,
                GoalsAgainst = r.GoalsAgainst,
                SavePct = r.SavePct,
                Shutout = r.Shutout,
                ToiSeconds = r.ToiSeconds
            });
            count++;
        }

        return Result.Success(count);
    }

    private async Task<Result<int>> IngestInjuriesAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlInjuriesFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Injuries", "Invalid injuries.json"));

        await dbContext.NhlPlayerInjuries.ExecuteDeleteAsync(ct);
        var now = DateTime.UtcNow;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var count = 0;

        foreach (var r in file.Injuries)
        {
            if (!seen.Add(r.InjuryId)) continue;
            dbContext.NhlPlayerInjuries.Add(new NhlPlayerInjuryEntity
            {
                InjuryId = r.InjuryId,
                TeamAbbreviation = r.TeamAbbreviation.ToUpperInvariant(),
                TeamName = r.TeamName,
                PlayerName = r.PlayerName,
                Position = r.Position,
                Status = r.Status,
                InjuryType = r.InjuryType,
                ReturnDate = r.ReturnDate,
                ShortComment = r.ShortComment,
                UpdatedUtc = r.UpdatedUtc,
                IngestedUtc = now
            });
            count++;
        }

        return Result.Success(count);
    }

    private async Task<Result<int>> IngestHighlightsAsync(ChalkboardDbContext dbContext, string path, CancellationToken ct)
    {
        var fileRes = await ReadJsonAsync<NhlHighlightsFile>(path, ct);
        if (!fileRes.TryGetValue(out var file))
            return Result.Failure<int>(fileRes.TryGetError(out var err) ? err : Error.Failure("NhlIngestion.Highlights", "Invalid highlights.json"));

        var lookup = new Dictionary<(string Date, string Away, string Home), NhlHighlightRecord>();
        foreach (var h in file.Highlights)
        {
            lookup[(h.GameDate, h.AwayTeamAbbreviation.ToUpperInvariant(), h.HomeTeamAbbreviation.ToUpperInvariant())] = h;
        }

        var games = await dbContext.NhlGames
            .Where(g => g.Season == file.Season && g.GameStatus == 3)
            .ToListAsync(ct);

        var matched = 0;
        foreach (var g in games)
        {
            var key = (g.GameDate, g.AwayTeamAbbreviation.ToUpperInvariant(), g.HomeTeamAbbreviation.ToUpperInvariant());
            if (lookup.TryGetValue(key, out var hl))
            {
                g.HighlightVideoUrl = hl.Url;
                g.HighlightVideoTitle = hl.Title;
                matched++;
            }
        }

        return Result.Success(matched);
    }

    private static int GetDatasetPriority(string dataset) => dataset switch
    {
        "teams" => 1,
        "nhl_team_stats" => 2,
        "players" => 3,
        "schedule" => 4,
        "nhl_highlights" => 5,
        "skater_season_stats" => 6,
        "goalie_season_stats" => 7,
        "nhl_team_game_logs" => 8,
        "nhl_skater_game_logs" => 9,
        "nhl_goalie_game_logs" => 10,
        "nhl_injuries" => 11,
        "nhl_pbp" => 12,
        "nhl_shots" => 13,
        "nhl_shifts" => 14,
        "nhl_replays" => 15,
        _ => 99
    };

    private static async Task<Result<T>> ReadJsonAsync<T>(string path, CancellationToken ct)
    {
        if (!File.Exists(path))
            return Result.Failure<T>(Error.NotFound("NhlIngestion.FileNotFound", $"File not found: '{path}'."));

        try
        {
            await using var stream = File.OpenRead(path);
            var parsed = await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, ct);
            if (parsed is null)
                return Result.Failure<T>(Error.BadRequest("NhlIngestion.EmptyJson", $"JSON file '{path}' deserialized to null."));
            return Result.Success(parsed);
        }
        catch (JsonException ex)
        {
            return Result.Failure<T>(Error.BadRequest("NhlIngestion.InvalidJson", $"Invalid JSON in '{path}': {ex.Message}"));
        }
    }
}
