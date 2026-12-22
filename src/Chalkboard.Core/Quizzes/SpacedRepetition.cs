namespace Chalkboard.Core.Quizzes;

public sealed record Sm2State(
    int Streak,
    double EaseFactor,
    int IntervalDays,
    DateTime? LastReviewedUtc,
    DateTime? NextReviewUtc)
{
    public static Sm2State Initial => new(
        Streak: 0,
        EaseFactor: 2.5,
        IntervalDays: 0,
        LastReviewedUtc: null,
        NextReviewUtc: null);
}

/// <summary>
/// Lightweight SM-2 spaced repetition scheduler for play recognition mastery.
/// </summary>
public static class Sm2Scheduler
{
    public const double MinEaseFactor = 1.3;
    public const double MaxEaseFactor = 3.0;

    public static Sm2State Review(Sm2State current, bool isCorrect, DateTime utcNow)
    {
        if (isCorrect)
        {
            var nextStreak = current.Streak + 1;
            var nextIntervalDays = nextStreak switch
            {
                1 => 1,
                2 => 3,
                _ => Math.Max(1, (int)Math.Round(Math.Max(1, current.IntervalDays) * current.EaseFactor))
            };
            var nextEase = Math.Clamp(current.EaseFactor + 0.1, MinEaseFactor, MaxEaseFactor);

            return new Sm2State(
                Streak: nextStreak,
                EaseFactor: Math.Round(nextEase, 2),
                IntervalDays: nextIntervalDays,
                LastReviewedUtc: utcNow,
                NextReviewUtc: utcNow.AddDays(nextIntervalDays));
        }
        else
        {
            var nextEase = Math.Clamp(current.EaseFactor - 0.25, MinEaseFactor, MaxEaseFactor);
            return new Sm2State(
                Streak: 0,
                EaseFactor: Math.Round(nextEase, 2),
                IntervalDays: 0,
                LastReviewedUtc: utcNow,
                NextReviewUtc: utcNow.AddMinutes(10));
        }
    }
}
