using Chalkboard.Core.Common;
using Chalkboard.Core.Quizzes;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Quizzes;

public sealed record PlayMasterySummary(
    int PlayDefinitionId,
    string Slug,
    string Name,
    string Category,
    string Difficulty,
    int TotalAttempts,
    int CorrectAttempts,
    double AccuracyPct,
    int Streak,
    double EaseFactor,
    int IntervalDays,
    DateTime? LastReviewedUtc,
    DateTime? NextReviewUtc,
    bool IsDue);

public sealed record LearningDashboardSummary(
    int TotalPlays,
    int StudiedPlays,
    int DueForReviewCount,
    int TotalAttempts,
    int CorrectAttempts,
    double OverallAccuracyPct,
    int BestStreak,
    IReadOnlyList<PlayMasterySummary> DuePlays,
    IReadOnlyList<PlayMasterySummary> WeakestPlays,
    IReadOnlyList<PlayMasterySummary> AllPlays);

public sealed class QuizProgressService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    public async Task<Result<PlayMasterySummary>> RecordAttemptAsync(
        int? userId,
        string playSlug,
        string quizMode,
        bool isCorrect,
        string selectedAnswer,
        string correctAnswer,
        int? responseTimeMs = null,
        CancellationToken cancellationToken = default)
    {
        if (userId is null or <= 0)
        {
            return Result.Failure<PlayMasterySummary>(
                Error.Unauthorized("QuizProgress.SignInRequired", "Sign in to save personal quiz progress and spaced-repetition mastery."));
        }

        if (string.IsNullOrWhiteSpace(playSlug))
        {
            return Result.Failure<PlayMasterySummary>(
                Error.BadRequest("QuizProgress.InvalidSlug", "A play slug is required to record a quiz attempt."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var play = await dbContext.PlayDefinitions
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == playSlug, cancellationToken);

        if (play is null)
        {
            return Result.Failure<PlayMasterySummary>(
                Error.NotFound("QuizProgress.PlayNotFound", $"Play '{playSlug}' was not found."));
        }

        var now = DateTime.UtcNow;

        dbContext.QuizAttempts.Add(new QuizAttemptEntity
        {
            UserId = userId.Value,
            PlayDefinitionId = play.Id,
            QuizMode = quizMode,
            IsCorrect = isCorrect,
            SelectedAnswer = Truncate(selectedAnswer, 120),
            CorrectAnswer = Truncate(correctAnswer, 120),
            ResponseTimeMs = responseTimeMs,
            AttemptedUtc = now
        });

        var mastery = await dbContext.PlayMasteries
            .FirstOrDefaultAsync(m => m.UserId == userId.Value && m.PlayDefinitionId == play.Id, cancellationToken);

        if (mastery is null)
        {
            mastery = new PlayMasteryEntity
            {
                UserId = userId.Value,
                PlayDefinitionId = play.Id,
                EaseFactor = 2.5
            };
            dbContext.PlayMasteries.Add(mastery);
        }

        var currentState = new Sm2State(
            Streak: mastery.Streak,
            EaseFactor: mastery.EaseFactor,
            IntervalDays: mastery.IntervalDays,
            LastReviewedUtc: mastery.LastReviewedUtc,
            NextReviewUtc: mastery.NextReviewUtc);

        var nextState = Sm2Scheduler.Review(currentState, isCorrect, now);

        mastery.TotalAttempts++;
        if (isCorrect)
        {
            mastery.CorrectAttempts++;
        }

        mastery.Streak = nextState.Streak;
        mastery.EaseFactor = nextState.EaseFactor;
        mastery.IntervalDays = nextState.IntervalDays;
        mastery.LastReviewedUtc = nextState.LastReviewedUtc;
        mastery.NextReviewUtc = nextState.NextReviewUtc;

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(ToSummary(play, mastery, now));
    }

    public async Task<Result<LearningDashboardSummary>> GetDashboardAsync(
        int? userId = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var now = DateTime.UtcNow;

        var plays = await dbContext.PlayDefinitions
            .AsNoTracking()
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Name)
            .ToListAsync(cancellationToken);

        var masteries = userId is > 0
            ? await dbContext.PlayMasteries
                .AsNoTracking()
                .Where(m => m.UserId == userId.Value)
                .ToDictionaryAsync(m => m.PlayDefinitionId, cancellationToken)
            : new Dictionary<int, PlayMasteryEntity>();

        var summaries = plays
            .Select(p => ToSummary(p, masteries.GetValueOrDefault(p.Id), now))
            .ToList();

        var totalAttempts = summaries.Sum(s => s.TotalAttempts);
        var correctAttempts = summaries.Sum(s => s.CorrectAttempts);
        var overallAccuracy = totalAttempts > 0
            ? Math.Round((double)correctAttempts * 100.0 / totalAttempts, 1)
            : 0.0;

        var bestStreak = summaries.Count > 0 ? summaries.Max(s => s.Streak) : 0;
        var studiedPlays = summaries.Count(s => s.TotalAttempts > 0);

        var duePlays = summaries
            .Where(s => s.IsDue)
            .OrderBy(s => s.TotalAttempts == 0 ? 1 : 0)
            .ThenBy(s => s.NextReviewUtc ?? DateTime.MinValue)
            .ThenBy(s => s.AccuracyPct)
            .ToList();

        var weakestPlays = summaries
            .Where(s => s.TotalAttempts > 0)
            .OrderBy(s => s.AccuracyPct)
            .ThenBy(s => s.EaseFactor)
            .ThenByDescending(s => s.TotalAttempts)
            .Take(4)
            .ToList();

        return Result.Success(new LearningDashboardSummary(
            TotalPlays: summaries.Count,
            StudiedPlays: studiedPlays,
            DueForReviewCount: duePlays.Count,
            TotalAttempts: totalAttempts,
            CorrectAttempts: correctAttempts,
            OverallAccuracyPct: overallAccuracy,
            BestStreak: bestStreak,
            DuePlays: duePlays,
            WeakestPlays: weakestPlays,
            AllPlays: summaries));
    }

    public Task<Result<IReadOnlyList<string>>> GetDueReviewSlugsAsync(
        int? userId = null,
        CancellationToken cancellationToken = default) =>
        GetDashboardAsync(userId, cancellationToken).Map<LearningDashboardSummary, IReadOnlyList<string>>(d =>
            d.DuePlays.Select(p => p.Slug).ToList());

    private static PlayMasterySummary ToSummary(
        PlayDefinitionEntity play,
        PlayMasteryEntity? mastery,
        DateTime utcNow)
    {
        var total = mastery?.TotalAttempts ?? 0;
        var correct = mastery?.CorrectAttempts ?? 0;
        var accuracy = total > 0 ? Math.Round((double)correct * 100.0 / total, 1) : 0.0;
        var isDue = mastery?.NextReviewUtc is null || mastery.NextReviewUtc <= utcNow;

        return new PlayMasterySummary(
            PlayDefinitionId: play.Id,
            Slug: play.Slug,
            Name: play.Name,
            Category: play.Category,
            Difficulty: play.Difficulty,
            TotalAttempts: total,
            CorrectAttempts: correct,
            AccuracyPct: accuracy,
            Streak: mastery?.Streak ?? 0,
            EaseFactor: mastery?.EaseFactor ?? 2.5,
            IntervalDays: mastery?.IntervalDays ?? 0,
            LastReviewedUtc: mastery?.LastReviewedUtc,
            NextReviewUtc: mastery?.NextReviewUtc,
            IsDue: isDue);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
