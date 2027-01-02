using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Dna;

public sealed class ModelCalibrationService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<string>> ComputeAndPersistAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var nba = await ComputeAndUpsertForSportAsync(db, "NBA", cancellationToken);
        var nhl = await ComputeAndUpsertForSportAsync(db, "NHL", cancellationToken);

        return Result.Success(
            $"NBA: {nba.TotalGraded} graded (Brier {nba.BrierScore:0.000}) · NHL: {nhl.TotalGraded} graded (Brier {nhl.BrierScore:0.000})");
    }

    public async Task<Result<ModelCalibrationReportDto>> GetLatestReportAsync(
        SportKind sport,
        CancellationToken cancellationToken = default)
    {
        var sportCode = sport == SportKind.Nhl ? "NHL" : "NBA";

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.ModelCalibrationSnapshots
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Sport == sportCode, cancellationToken);

        if (entity is not null)
        {
            var buckets = JsonSerializer.Deserialize<List<CalibrationBucketDto>>(entity.BucketsJson, JsonOptions) ?? [];
            var trend = JsonSerializer.Deserialize<List<CalibrationTrendPointDto>>(entity.TrendJson, JsonOptions) ?? [];

            return Result.Success(new ModelCalibrationReportDto(
                Sport: entity.Sport,
                Season: entity.Season,
                TotalGraded: entity.TotalGraded,
                CorrectCount: entity.CorrectCount,
                AccuracyPct: entity.AccuracyPct,
                BrierScore: entity.BrierScore,
                LogLoss: entity.LogLoss,
                HomePickAccuracyPct: entity.HomePickAccuracyPct,
                AwayPickAccuracyPct: entity.AwayPickAccuracyPct,
                HomePredictedRatePct: entity.HomePredictedRatePct,
                HomeActualWinRatePct: entity.HomeActualWinRatePct,
                UpsetRatePct: entity.UpsetRatePct,
                Buckets: buckets,
                Trend: trend,
                ComputedUtc: entity.ComputedUtc));
        }

        // Compute on-the-fly fallback if the background job has not run yet.
        var fallback = await ComputeReportFromSnapshotsAsync(db, sportCode, cancellationToken);
        return Result.Success(fallback);
    }

    private static async Task<ModelCalibrationReportDto> ComputeAndUpsertForSportAsync(
        ChalkboardDbContext db,
        string sportCode,
        CancellationToken ct)
    {
        var report = await ComputeReportFromSnapshotsAsync(db, sportCode, ct);

        var existing = await db.ModelCalibrationSnapshots
            .FirstOrDefaultAsync(x => x.Sport == sportCode, ct);

        var bucketsJson = JsonSerializer.Serialize(report.Buckets, JsonOptions);
        var trendJson = JsonSerializer.Serialize(report.Trend, JsonOptions);

        if (existing is null)
        {
            db.ModelCalibrationSnapshots.Add(new ModelCalibrationSnapshotEntity
            {
                Sport = report.Sport,
                Season = report.Season,
                TotalGraded = report.TotalGraded,
                CorrectCount = report.CorrectCount,
                AccuracyPct = report.AccuracyPct,
                BrierScore = report.BrierScore,
                LogLoss = report.LogLoss,
                HomePickAccuracyPct = report.HomePickAccuracyPct,
                AwayPickAccuracyPct = report.AwayPickAccuracyPct,
                HomePredictedRatePct = report.HomePredictedRatePct,
                HomeActualWinRatePct = report.HomeActualWinRatePct,
                UpsetRatePct = report.UpsetRatePct,
                BucketsJson = bucketsJson,
                TrendJson = trendJson,
                ComputedUtc = report.ComputedUtc
            });
        }
        else
        {
            existing.Season = report.Season;
            existing.TotalGraded = report.TotalGraded;
            existing.CorrectCount = report.CorrectCount;
            existing.AccuracyPct = report.AccuracyPct;
            existing.BrierScore = report.BrierScore;
            existing.LogLoss = report.LogLoss;
            existing.HomePickAccuracyPct = report.HomePickAccuracyPct;
            existing.AwayPickAccuracyPct = report.AwayPickAccuracyPct;
            existing.HomePredictedRatePct = report.HomePredictedRatePct;
            existing.HomeActualWinRatePct = report.HomeActualWinRatePct;
            existing.UpsetRatePct = report.UpsetRatePct;
            existing.BucketsJson = bucketsJson;
            existing.TrendJson = trendJson;
            existing.ComputedUtc = report.ComputedUtc;
        }

        await db.SaveChangesAsync(ct);
        return report;
    }

    private static async Task<ModelCalibrationReportDto> ComputeReportFromSnapshotsAsync(
        ChalkboardDbContext db,
        string sportCode,
        CancellationToken ct)
    {
        var rows = await db.GamePredictionSnapshots
            .AsNoTracking()
            .Where(s => s.Sport == sportCode
                && s.IsGraded
                && s.ActualHomeScore != null
                && s.ActualAwayScore != null)
            .OrderBy(s => s.GameDate)
            .Select(s => new
            {
                s.Season,
                s.GameDate,
                s.HomeWinProbabilityPct,
                s.AwayWinProbabilityPct,
                ActualHomeScore = s.ActualHomeScore!.Value,
                ActualAwayScore = s.ActualAwayScore!.Value,
                PredictionCorrect = s.PredictionCorrect ?? false,
                WasUpset = s.WasUpset ?? false
            })
            .ToListAsync(ct);

        var season = rows.Count > 0 ? rows[^1].Season : string.Empty;
        var samples = rows
            .Select(r => new GradedPredictionSample(
                r.GameDate,
                r.HomeWinProbabilityPct,
                r.AwayWinProbabilityPct,
                r.ActualHomeScore,
                r.ActualAwayScore,
                r.PredictionCorrect,
                r.WasUpset))
            .ToList();

        return ModelCalibrationEngine.Compute(sportCode, season, samples, DateTime.UtcNow);
    }
}
