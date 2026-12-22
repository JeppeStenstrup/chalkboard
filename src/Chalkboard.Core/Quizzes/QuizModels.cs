using Chalkboard.Core.Common;
using Chalkboard.Core.Playbook;

namespace Chalkboard.Core.Quizzes;

public static class QuizModes
{
    public const string IdentifyAction = "identify-action";
    public const string MakeTheRead = "make-the-read";
    public const string ReadCoverage = "read-coverage";
}

public sealed record QuizOption(
    string Value,
    string Label,
    string? Subtitle = null);

public sealed record QuizQuestion(
    string Mode,
    PlaybookPlay Play,
    IReadOnlyList<PlayKeyframe> Keyframes,
    string Prompt,
    string? SubPrompt,
    string CorrectValue,
    string CorrectLabel,
    string Explanation,
    IReadOnlyList<QuizOption> Options,
    bool IsCourtClickTarget = false,
    string? CoverageName = null);

public static class QuizGenerator
{
    public static Result<QuizQuestion> CreateIdentifyActionQuestion(
        IReadOnlyList<PlaybookPlay> allPlays,
        PlaybookPlay? targetPlay = null,
        Random? random = null)
    {
        if (allPlays.Count < 2)
        {
            return Result.Failure<QuizQuestion>(
                Error.BadRequest("Quiz.InsufficientPlays", "At least two playbook actions are required to build a quiz."));
        }

        var rng = random ?? Random.Shared;
        var chosen = targetPlay ?? allPlays[rng.Next(allPlays.Count)];

        var distractors = allPlays
            .Where(p => !string.Equals(p.Slug, chosen.Slug, StringComparison.OrdinalIgnoreCase))
            .OrderBy(_ => rng.Next())
            .Take(3)
            .ToList();

        var options = new List<QuizOption>(distractors.Count + 1)
        {
            new(chosen.Slug, chosen.Name, chosen.Category)
        };
        options.AddRange(distractors.Select(d => new QuizOption(d.Slug, d.Name, d.Category)));

        var shuffled = options.OrderBy(_ => rng.Next()).ToList();

        return Result.Success(new QuizQuestion(
            Mode: QuizModes.IdentifyAction,
            Play: chosen,
            Keyframes: chosen.Keyframes,
            Prompt: "Watch the animated sequence and identify the NBA offensive action.",
            SubPrompt: "Titles and coaching cues are hidden until you answer.",
            CorrectValue: chosen.Slug,
            CorrectLabel: chosen.Name,
            Explanation: $"{chosen.Summary} Primary read: {chosen.PrimaryRead}",
            Options: shuffled));
    }
}
