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
    string? CoverageName = null,
    IReadOnlyList<PlayKeyframe>? RevealKeyframes = null,
    string? BallHolderId = null);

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

    public static Result<QuizQuestion> CreateMakeTheReadQuestion(
        IReadOnlyList<PlaybookPlay> allPlays,
        PlaybookPlay? targetPlay = null,
        Random? random = null)
    {
        var rng = random ?? Random.Shared;

        var eligible = allPlays
            .Select(p => (Play: p, Read: ExtractReadScenario(p)))
            .Where(x => x.Read is not null)
            .ToList();

        if (eligible.Count == 0)
        {
            return Result.Failure<QuizQuestion>(
                Error.BadRequest("Quiz.NoReadScenarios", "No plays contain a pass-read sequence for 'Make the Read'."));
        }

        var selected = targetPlay is not null
            ? eligible.FirstOrDefault(x => string.Equals(x.Play.Slug, targetPlay.Slug, StringComparison.OrdinalIgnoreCase))
            : default;

        if (selected.Play is null)
        {
            selected = eligible[rng.Next(eligible.Count)];
        }

        var (play, read) = (selected.Play, selected.Read!);
        var decisionFrame = read.DecisionKeyframes[^1];
        var ballHolder = decisionFrame.Offense.FirstOrDefault(p =>
            string.Equals(p.Id, read.PasserId, StringComparison.OrdinalIgnoreCase));
        var targetPlayer = decisionFrame.Offense.FirstOrDefault(p =>
            string.Equals(p.Id, read.TargetPlayerId, StringComparison.OrdinalIgnoreCase));

        var options = decisionFrame.Offense
            .Where(p => !string.Equals(p.Id, read.PasserId, StringComparison.OrdinalIgnoreCase))
            .Select(p => new QuizOption(
                Value: p.Id,
                Label: $"Pass to Player {p.Label}",
                Subtitle: "Click on court or select here"))
            .ToList();

        var passerLabel = ballHolder?.Label ?? read.PasserId;
        var targetLabel = targetPlayer is not null ? $"Player {targetPlayer.Label}" : read.TargetPlayerId;

        return Result.Success(new QuizQuestion(
            Mode: QuizModes.MakeTheRead,
            Play: play,
            Keyframes: read.DecisionKeyframes,
            Prompt: $"Play pauses mid-action ({play.Name}): Player {passerLabel} has the ball — who is the open read?",
            SubPrompt: "Click the open offensive player directly on the half-court diagram (or pick below).",
            CorrectValue: read.TargetPlayerId,
            CorrectLabel: targetLabel,
            Explanation: $"{play.PrimaryRead} ({read.CompletionCaption})",
            Options: options,
            IsCourtClickTarget: true,
            RevealKeyframes: play.Keyframes,
            BallHolderId: read.PasserId));
    }

    public static Result<QuizQuestion> CreateReadCoverageQuestion(
        IReadOnlyList<PlaybookPlay> allPlays,
        string? excludeCoverage = null,
        Random? random = null)
    {
        var rng = random ?? Random.Shared;

        var coveragePairs = allPlays
            .SelectMany(p => p.Coverages.Select(c => (Play: p, Coverage: c)))
            .Where(x => x.Coverage.Keyframes.Count > 0)
            .ToList();

        if (coveragePairs.Count < 2)
        {
            return Result.Failure<QuizQuestion>(
                Error.BadRequest("Quiz.InsufficientCoverages", "At least two defensive coverage variants are required."));
        }

        var pool = string.IsNullOrWhiteSpace(excludeCoverage)
            ? coveragePairs
            : coveragePairs.Where(x => !string.Equals(x.Coverage.Coverage, excludeCoverage, StringComparison.OrdinalIgnoreCase)).ToList();

        if (pool.Count == 0)
        {
            pool = coveragePairs;
        }

        var chosen = pool[rng.Next(pool.Count)];

        var distinctCoverages = coveragePairs
            .Select(x => x.Coverage.Coverage)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(_ => rng.Next())
            .ToList();

        var options = distinctCoverages
            .Select(c => new QuizOption(c, c, GetCoverageHint(c)))
            .ToList();

        return Result.Success(new QuizQuestion(
            Mode: QuizModes.ReadCoverage,
            Play: chosen.Play,
            Keyframes: chosen.Coverage.Keyframes,
            Prompt: "Watch how the defenders (X1 & X5) react to the ball screen. Which defensive coverage is this?",
            SubPrompt: "Focus on the screener's defender (X5) and the ball defender's screen navigation (X1).",
            CorrectValue: chosen.Coverage.Coverage,
            CorrectLabel: $"{chosen.Coverage.Coverage} Coverage",
            Explanation: $"{chosen.Coverage.Summary} Best read: {chosen.Coverage.ReadAnswer}. Counter: {chosen.Coverage.CounterAction}",
            Options: options,
            CoverageName: chosen.Coverage.Coverage));
    }

    private sealed record ReadScenario(
        string PasserId,
        string TargetPlayerId,
        IReadOnlyList<PlayKeyframe> DecisionKeyframes,
        string CompletionCaption);

    private static ReadScenario? ExtractReadScenario(PlaybookPlay play)
    {
        if (play.Keyframes.Count < 2)
        {
            return null;
        }

        // Look for the last keyframe that contains a pass action or a ball-holder transfer
        for (var i = play.Keyframes.Count - 1; i >= 1; i--)
        {
            var frame = play.Keyframes[i];
            var prev = play.Keyframes[i - 1];

            var passAction = frame.Actions.FirstOrDefault(a =>
                string.Equals(a.Type, "pass", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(a.ToPlayerId));

            string? passerId = null;
            string? targetId = null;

            if (passAction is not null)
            {
                passerId = passAction.FromPlayerId;
                targetId = passAction.ToPlayerId;
            }
            else if (!string.Equals(frame.BallHolderId, prev.BallHolderId, StringComparison.OrdinalIgnoreCase))
            {
                passerId = prev.BallHolderId;
                targetId = frame.BallHolderId;
            }

            if (string.IsNullOrWhiteSpace(passerId) || string.IsNullOrWhiteSpace(targetId))
            {
                continue;
            }

            // Build decision keyframes: animate up to the decision point with the passer still holding the ball
            // and without revealing the final pass arrow.
            var decisionFrames = new List<PlayKeyframe>(i + 1);
            for (var k = 0; k < i; k++)
            {
                decisionFrames.Add(play.Keyframes[k]);
            }

            var frozenDecision = frame with
            {
                BallHolderId = passerId,
                Actions = frame.Actions
                    .Where(a => !string.Equals(a.Type, "pass", StringComparison.OrdinalIgnoreCase))
                    .ToList()
            };
            decisionFrames.Add(frozenDecision);

            return new ReadScenario(passerId, targetId, decisionFrames, frame.Caption);
        }

        return null;
    }

    private static string GetCoverageHint(string coverage) => coverage.ToLowerInvariant() switch
    {
        "drop" => "Big stays low to protect the paint",
        "switch" => "Defenders trade assignments on the screen",
        "hedge" => "Big jumps out hard past the screen level",
        "ice" => "Ball defender forces away from middle to sideline",
        _ => "Pick-and-roll defensive scheme"
    };
}
