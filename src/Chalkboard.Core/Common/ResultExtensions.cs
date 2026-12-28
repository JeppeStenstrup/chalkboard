namespace Chalkboard.Core.Common;

public static class ResultExtensions
{
    // --- Result (non-generic) ---

    public static Result TapError(this Result result, Action<Error> onFailure) =>
        result.OnFailure(onFailure);

    public static Task<Result> TapErrorAsync(this Result result, Func<Error, Task> onFailure) =>
        result.OnFailureAsync(onFailure);

    public static async Task<Result> Ensure(this Task<Result> resultTask, Func<bool> predicate, Error error) =>
        (await resultTask).Ensure(predicate, error);

    public static async Task<Result> Ensure(this Task<Result> resultTask, Func<bool> predicate, Func<Error> errorFactory) =>
        (await resultTask).Ensure(predicate, errorFactory);

    public static async Task<Result> EnsureAsync(this Task<Result> resultTask, Func<Task<bool>> predicate, Error error) =>
        await (await resultTask).EnsureAsync(predicate, error);

    public static async Task<Result> EnsureAsync(this Task<Result> resultTask, Func<Task<bool>> predicate, Func<Error> errorFactory) =>
        await (await resultTask).EnsureAsync(predicate, errorFactory);

    public static async Task<Result<TNext>> Map<TNext>(this Task<Result> resultTask, Func<TNext> map) =>
        (await resultTask).Map(map);

    public static async Task<Result<TNext>> MapAsync<TNext>(this Task<Result> resultTask, Func<Task<TNext>> map) =>
        await (await resultTask).MapAsync(map);

    public static async Task<Result<TNext>> Bind<TNext>(this Task<Result> resultTask, Func<Result<TNext>> bind) =>
        (await resultTask).Bind(bind);

    public static async Task<Result> Bind(this Task<Result> resultTask, Func<Result> bind) =>
        (await resultTask).Bind(bind);

    public static async Task<Result<TNext>> BindAsync<TNext>(this Task<Result> resultTask, Func<Task<Result<TNext>>> bind) =>
        await (await resultTask).BindAsync(bind);

    public static async Task<Result> BindAsync(this Task<Result> resultTask, Func<Task<Result>> bind) =>
        await (await resultTask).BindAsync(bind);

    public static async Task<Result> Tap(this Task<Result> resultTask, Action onSuccess) =>
        (await resultTask).Tap(onSuccess);

    public static async Task<Result> TapAsync(this Task<Result> resultTask, Func<Task> onSuccess) =>
        await (await resultTask).TapAsync(onSuccess);

    public static async Task<Result> OnSuccess(this Task<Result> resultTask, Action onSuccess) =>
        (await resultTask).OnSuccess(onSuccess);

    public static async Task<Result> OnSuccessAsync(this Task<Result> resultTask, Func<Task> onSuccess) =>
        await (await resultTask).OnSuccessAsync(onSuccess);

    public static async Task<Result> OnFailure(this Task<Result> resultTask, Action<Error> onFailure) =>
        (await resultTask).OnFailure(onFailure);

    public static async Task<Result> OnFailureAsync(this Task<Result> resultTask, Func<Error, Task> onFailure) =>
        await (await resultTask).OnFailureAsync(onFailure);

    public static Task<Result> TapError(this Task<Result> resultTask, Action<Error> onFailure) =>
        resultTask.OnFailure(onFailure);

    public static Task<Result> TapErrorAsync(this Task<Result> resultTask, Func<Error, Task> onFailure) =>
        resultTask.OnFailureAsync(onFailure);

    public static async Task<TOutput> MatchAsync<TOutput>(
        this Task<Result> resultTask,
        Func<TOutput> onSuccess,
        Func<Error, TOutput> onFailure) =>
        (await resultTask).Match(onSuccess, onFailure);

    public static async Task<TOutput> MatchAsync<TOutput>(
        this Task<Result> resultTask,
        Func<Task<TOutput>> onSuccess,
        Func<Error, Task<TOutput>> onFailure) =>
        await (await resultTask).MatchAsync(onSuccess, onFailure);

    public static async Task SwitchAsync(
        this Task<Result> resultTask,
        Action onSuccess,
        Action<Error> onFailure) =>
        (await resultTask).Switch(onSuccess, onFailure);

    public static async Task SwitchAsync(
        this Task<Result> resultTask,
        Func<Task> onSuccess,
        Func<Error, Task> onFailure) =>
        await (await resultTask).SwitchAsync(onSuccess, onFailure);

    public static async Task<TOutput> HandleAsync<TOutput>(
        this Task<Result> resultTask,
        Func<TOutput> onSuccess,
        Func<Error, TOutput> onFailure) =>
        (await resultTask).Handle(onSuccess, onFailure);

    public static async Task HandleAsync(
        this Task<Result> resultTask,
        Action onSuccess,
        Action<Error> onFailure) =>
        (await resultTask).Handle(onSuccess, onFailure);

    public static async Task HandleAsync(
        this Task<Result> resultTask,
        Func<Task> onSuccess,
        Func<Error, Task> onFailure) =>
        await (await resultTask).HandleAsync(onSuccess, onFailure);

    public static async Task HandleAsync(
        this Task<Result> resultTask,
        Func<Task> onSuccess,
        Action<Error> onFailure) =>
        await (await resultTask).HandleAsync(onSuccess, onFailure);

    public static async Task HandleAsync(
        this ValueTask<Result> resultTask,
        Action onSuccess,
        Action<Error> onFailure) =>
        (await resultTask).Handle(onSuccess, onFailure);

    public static async Task HandleAsync(
        this ValueTask<Result> resultTask,
        Func<Task> onSuccess,
        Func<Error, Task> onFailure) =>
        await (await resultTask).HandleAsync(onSuccess, onFailure);

    public static async Task HandleAsync(
        this ValueTask<Result> resultTask,
        Func<Task> onSuccess,
        Action<Error> onFailure) =>
        await (await resultTask).HandleAsync(onSuccess, onFailure);

    public static async Task<TOutput> MatchAsync<TOutput>(
        this ValueTask<Result> resultTask,
        Func<TOutput> onSuccess,
        Func<Error, TOutput> onFailure) =>
        (await resultTask).Match(onSuccess, onFailure);

    // --- Result<TValue> ---

    public static Result<TValue> TapError<TValue>(this Result<TValue> result, Action<Error> onFailure) =>
        result.OnFailure(onFailure);

    public static Task<Result<TValue>> TapErrorAsync<TValue>(this Result<TValue> result, Func<Error, Task> onFailure) =>
        result.OnFailureAsync(onFailure);

    public static async Task<Result<TValue>> Ensure<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, bool> predicate,
        Error error) =>
        (await resultTask).Ensure(predicate, error);

    public static async Task<Result<TValue>> Ensure<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, bool> predicate,
        Func<TValue, Error> errorFactory) =>
        (await resultTask).Ensure(predicate, errorFactory);

    public static async Task<Result<TValue>> EnsureAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task<bool>> predicate,
        Error error) =>
        await (await resultTask).EnsureAsync(predicate, error);

    public static async Task<Result<TValue>> EnsureAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task<bool>> predicate,
        Func<TValue, Error> errorFactory) =>
        await (await resultTask).EnsureAsync(predicate, errorFactory);

    public static async Task<Result<TNext>> Map<TValue, TNext>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, TNext> map) =>
        (await resultTask).Map(map);

    public static async Task<Result<TNext>> MapAsync<TValue, TNext>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task<TNext>> map) =>
        await (await resultTask).MapAsync(map);

    public static async Task<Result<TNext>> Bind<TValue, TNext>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Result<TNext>> bind) =>
        (await resultTask).Bind(bind);

    public static async Task<Result> Bind<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Result> bind) =>
        (await resultTask).Bind(bind);

    public static async Task<Result<TNext>> BindAsync<TValue, TNext>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task<Result<TNext>>> bind) =>
        await (await resultTask).BindAsync(bind);

    public static async Task<Result> BindAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task<Result>> bind) =>
        await (await resultTask).BindAsync(bind);

    public static async Task<Result<TValue>> Tap<TValue>(
        this Task<Result<TValue>> resultTask,
        Action<TValue> onSuccess) =>
        (await resultTask).Tap(onSuccess);

    public static async Task<Result<TValue>> TapAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task> onSuccess) =>
        await (await resultTask).TapAsync(onSuccess);

    public static async Task<Result<TValue>> OnSuccess<TValue>(
        this Task<Result<TValue>> resultTask,
        Action<TValue> onSuccess) =>
        (await resultTask).OnSuccess(onSuccess);

    public static async Task<Result<TValue>> OnSuccessAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task> onSuccess) =>
        await (await resultTask).OnSuccessAsync(onSuccess);

    public static async Task<Result<TValue>> OnFailure<TValue>(
        this Task<Result<TValue>> resultTask,
        Action<Error> onFailure) =>
        (await resultTask).OnFailure(onFailure);

    public static async Task<Result<TValue>> OnFailureAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<Error, Task> onFailure) =>
        await (await resultTask).OnFailureAsync(onFailure);

    public static Task<Result<TValue>> TapError<TValue>(
        this Task<Result<TValue>> resultTask,
        Action<Error> onFailure) =>
        resultTask.OnFailure(onFailure);

    public static Task<Result<TValue>> TapErrorAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<Error, Task> onFailure) =>
        resultTask.OnFailureAsync(onFailure);

    public static async Task<TOutput> MatchAsync<TValue, TOutput>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, TOutput> onSuccess,
        Func<Error, TOutput> onFailure) =>
        (await resultTask).Match(onSuccess, onFailure);

    public static async Task<TOutput> MatchAsync<TValue, TOutput>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task<TOutput>> onSuccess,
        Func<Error, Task<TOutput>> onFailure) =>
        await (await resultTask).MatchAsync(onSuccess, onFailure);

    public static async Task SwitchAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Action<TValue> onSuccess,
        Action<Error> onFailure) =>
        (await resultTask).Switch(onSuccess, onFailure);

    public static async Task SwitchAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task> onSuccess,
        Func<Error, Task> onFailure) =>
        await (await resultTask).SwitchAsync(onSuccess, onFailure);

    public static async Task<TOutput> HandleAsync<TValue, TOutput>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, TOutput> onSuccess,
        Func<Error, TOutput> onFailure) =>
        (await resultTask).Handle(onSuccess, onFailure);

    public static async Task HandleAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Action<TValue> onSuccess,
        Action<Error> onFailure) =>
        (await resultTask).Handle(onSuccess, onFailure);

    public static async Task HandleAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task> onSuccess,
        Func<Error, Task> onFailure) =>
        await (await resultTask).HandleAsync(onSuccess, onFailure);

    public static async Task HandleAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, Task> onSuccess,
        Action<Error> onFailure) =>
        await (await resultTask).HandleAsync(onSuccess, onFailure);

    public static async Task HandleAsync<TValue>(
        this ValueTask<Result<TValue>> resultTask,
        Action<TValue> onSuccess,
        Action<Error> onFailure) =>
        (await resultTask).Handle(onSuccess, onFailure);

    public static async Task HandleAsync<TValue>(
        this ValueTask<Result<TValue>> resultTask,
        Func<TValue, Task> onSuccess,
        Func<Error, Task> onFailure) =>
        await (await resultTask).HandleAsync(onSuccess, onFailure);

    public static async Task HandleAsync<TValue>(
        this ValueTask<Result<TValue>> resultTask,
        Func<TValue, Task> onSuccess,
        Action<Error> onFailure) =>
        await (await resultTask).HandleAsync(onSuccess, onFailure);

    public static async Task<TOutput> MatchAsync<TValue, TOutput>(
        this ValueTask<Result<TValue>> resultTask,
        Func<TValue, TOutput> onSuccess,
        Func<Error, TOutput> onFailure) =>
        (await resultTask).Match(onSuccess, onFailure);

    // --- Result<TValue, TError> ---

    public static Result<TValue, TError> TapError<TValue, TError>(
        this Result<TValue, TError> result,
        Action<TError> onFailure) =>
        result.OnFailure(onFailure);

    public static Task<Result<TValue, TError>> TapErrorAsync<TValue, TError>(
        this Result<TValue, TError> result,
        Func<TError, Task> onFailure) =>
        result.OnFailureAsync(onFailure);

    public static async Task<Result<TValue, TError>> Ensure<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, bool> predicate,
        TError error) =>
        (await resultTask).Ensure(predicate, error);

    public static async Task<Result<TValue, TError>> Ensure<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, bool> predicate,
        Func<TValue, TError> errorFactory) =>
        (await resultTask).Ensure(predicate, errorFactory);

    public static async Task<Result<TValue, TError>> EnsureAsync<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, Task<bool>> predicate,
        TError error) =>
        await (await resultTask).EnsureAsync(predicate, error);

    public static async Task<Result<TValue, TError>> EnsureAsync<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, Task<bool>> predicate,
        Func<TValue, TError> errorFactory) =>
        await (await resultTask).EnsureAsync(predicate, errorFactory);

    public static async Task<Result<TNext, TError>> Map<TValue, TError, TNext>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, TNext> map) =>
        (await resultTask).Map(map);

    public static async Task<Result<TNext, TError>> MapAsync<TValue, TError, TNext>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, Task<TNext>> map) =>
        await (await resultTask).MapAsync(map);

    public static async Task<Result<TValue, TNextError>> MapError<TValue, TError, TNextError>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TError, TNextError> mapError) =>
        (await resultTask).MapError(mapError);

    public static async Task<Result<TNext, TError>> Bind<TValue, TError, TNext>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, Result<TNext, TError>> bind) =>
        (await resultTask).Bind(bind);

    public static async Task<Result<TNext, TError>> BindAsync<TValue, TError, TNext>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, Task<Result<TNext, TError>>> bind) =>
        await (await resultTask).BindAsync(bind);

    public static async Task<Result<TValue, TError>> Tap<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Action<TValue> onSuccess) =>
        (await resultTask).Tap(onSuccess);

    public static async Task<Result<TValue, TError>> TapAsync<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, Task> onSuccess) =>
        await (await resultTask).TapAsync(onSuccess);

    public static async Task<Result<TValue, TError>> OnSuccess<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Action<TValue> onSuccess) =>
        (await resultTask).OnSuccess(onSuccess);

    public static async Task<Result<TValue, TError>> OnSuccessAsync<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, Task> onSuccess) =>
        await (await resultTask).OnSuccessAsync(onSuccess);

    public static async Task<Result<TValue, TError>> OnFailure<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Action<TError> onFailure) =>
        (await resultTask).OnFailure(onFailure);

    public static async Task<Result<TValue, TError>> OnFailureAsync<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TError, Task> onFailure) =>
        await (await resultTask).OnFailureAsync(onFailure);

    public static Task<Result<TValue, TError>> TapError<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Action<TError> onFailure) =>
        resultTask.OnFailure(onFailure);

    public static Task<Result<TValue, TError>> TapErrorAsync<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TError, Task> onFailure) =>
        resultTask.OnFailureAsync(onFailure);

    public static async Task<TOutput> MatchAsync<TValue, TError, TOutput>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, TOutput> onSuccess,
        Func<TError, TOutput> onFailure) =>
        (await resultTask).Match(onSuccess, onFailure);

    public static async Task<TOutput> MatchAsync<TValue, TError, TOutput>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, Task<TOutput>> onSuccess,
        Func<TError, Task<TOutput>> onFailure) =>
        await (await resultTask).MatchAsync(onSuccess, onFailure);

    public static async Task SwitchAsync<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Action<TValue> onSuccess,
        Action<TError> onFailure) =>
        (await resultTask).Switch(onSuccess, onFailure);

    public static async Task SwitchAsync<TValue, TError>(
        this Task<Result<TValue, TError>> resultTask,
        Func<TValue, Task> onSuccess,
        Func<TError, Task> onFailure) =>
        await (await resultTask).SwitchAsync(onSuccess, onFailure);
}
