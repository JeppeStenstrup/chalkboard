using Chalkboard.Core.Common;
using Chalkboard.Core.Playbook;
using Chalkboard.Core.Quizzes;
using Chalkboard.Data.Playbook;
using Chalkboard.Data.Quizzes;
using Mediator;

namespace Chalkboard.Application.Features.Quizzes;

public sealed record QuizInitVm(
    IReadOnlyList<PlaybookPlay> AllPlays,
    LearningDashboardSummary? Dashboard,
    IReadOnlyList<string> DueReviewSlugs);

public sealed record GetQuizInitQuery(int? UserId, bool LoadDueReviews) : IQuery<Result<QuizInitVm>>;

public sealed class GetQuizInitQueryHandler(
    PlaybookService playbookService,
    QuizProgressService quizProgressService) : IQueryHandler<GetQuizInitQuery, Result<QuizInitVm>>
{
    public async ValueTask<Result<QuizInitVm>> Handle(
        GetQuizInitQuery query,
        CancellationToken cancellationToken)
    {
        var playsTask = playbookService.GetAllPlaysAsync(cancellationToken);
        var dashTask = query.UserId is > 0
            ? quizProgressService.GetDashboardAsync(query.UserId, cancellationToken)
            : Task.FromResult(Result.Failure<LearningDashboardSummary>(Error.Unauthorized("Quiz.Anon", "Anonymous.")));
        var dueTask = query.LoadDueReviews && query.UserId is > 0
            ? quizProgressService.GetDueReviewSlugsAsync(query.UserId, cancellationToken)
            : Task.FromResult(Result.Success<IReadOnlyList<string>>([]));

        await Task.WhenAll(playsTask, dashTask, dueTask);

        var playsRes = await playsTask;
        if (!playsRes.TryGetValue(out var plays))
            return Result.Failure<QuizInitVm>(
                playsRes.TryGetError(out var err) ? err : Error.Failure("Quiz.Plays", "Failed to load plays."));

        var dash = (await dashTask).TryGetValue(out var d) ? d : null;
        var due = (await dueTask).TryGetValue(out var ds) ? ds : [];

        return Result.Success(new QuizInitVm(plays, dash, due));
    }
}

public sealed record RecordQuizAttemptResultVm(
    PlayMasterySummary? Mastery,
    LearningDashboardSummary? Dashboard);

public sealed record RecordQuizAttemptCommand(
    int? UserId,
    string PlaySlug,
    string QuizMode,
    bool IsCorrect,
    string SelectedAnswer,
    string CorrectAnswer,
    int ResponseTimeMs) : ICommand<Result<RecordQuizAttemptResultVm>>;

public sealed class RecordQuizAttemptCommandHandler(QuizProgressService quizProgressService)
    : ICommandHandler<RecordQuizAttemptCommand, Result<RecordQuizAttemptResultVm>>
{
    public async ValueTask<Result<RecordQuizAttemptResultVm>> Handle(
        RecordQuizAttemptCommand command,
        CancellationToken cancellationToken)
    {
        var recRes = await quizProgressService.RecordAttemptAsync(
            command.UserId,
            command.PlaySlug,
            command.QuizMode,
            command.IsCorrect,
            command.SelectedAnswer,
            command.CorrectAnswer,
            command.ResponseTimeMs,
            cancellationToken);

        var mastery = recRes.TryGetValue(out var m) ? m : null;
        var dashRes = await quizProgressService.GetDashboardAsync(command.UserId, cancellationToken);
        var dash = dashRes.TryGetValue(out var d) ? d : null;

        return Result.Success(new RecordQuizAttemptResultVm(mastery, dash));
    }
}
