namespace Chalkboard.Web.Http;

using Chalkboard.Core.Common;
using Microsoft.AspNetCore.Http;
using HttpResults = Microsoft.AspNetCore.Http.Results;

public static class ResultHttpExtensions
{
    public static IResult ToHttpResult(this Result result, Func<IResult>? onSuccess = null) => result switch
    {
        Unit => onSuccess is not null ? onSuccess() : HttpResults.NoContent(),
        Error error => error.ToHttpResult(),
    };

    public static IResult ToHttpResult<TValue>(this Result<TValue> result, Func<TValue, IResult>? onSuccess = null) => result switch
    {
        Success<TValue>(var value) => onSuccess is not null ? onSuccess(value) : HttpResults.Ok(value),
        Error error => error.ToHttpResult(),
    };

    public static async Task<IResult> ToHttpResultAsync(
        this Task<Result> resultTask,
        Func<IResult>? onSuccess = null) =>
        (await resultTask).ToHttpResult(onSuccess);

    public static async Task<IResult> ToHttpResultAsync<TValue>(
        this Task<Result<TValue>> resultTask,
        Func<TValue, IResult>? onSuccess = null) =>
        (await resultTask).ToHttpResult(onSuccess);

    public static async Task<IResult> ToHttpResultAsync(
        this ValueTask<Result> resultTask,
        Func<IResult>? onSuccess = null) =>
        (await resultTask).ToHttpResult(onSuccess);

    public static async Task<IResult> ToHttpResultAsync<TValue>(
        this ValueTask<Result<TValue>> resultTask,
        Func<TValue, IResult>? onSuccess = null) =>
        (await resultTask).ToHttpResult(onSuccess);
}
