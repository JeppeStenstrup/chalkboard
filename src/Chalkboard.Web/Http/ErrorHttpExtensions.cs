namespace Chalkboard.Web.Http;

using Chalkboard.Core.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using HttpResults = Microsoft.AspNetCore.Http.Results;

public static class ErrorHttpExtensions
{
    private const string FailureLoggedItemKey = "Chalkboard.FailureLogged";

    public static IResult ToHttpResult(this Error error) => error switch
    {
        ValidationError validation => HttpResults.ValidationProblem(
            CopyValidationErrors(validation.Errors)),
        BadRequestError badRequest => HttpResults.BadRequest(new { error = badRequest.Description }),
        NotFoundError notFound => HttpResults.NotFound(new { error = notFound.Description }),
        ConflictError conflict => HttpResults.Conflict(new { error = conflict.Description }),
        UnauthorizedError => HttpResults.Unauthorized(),
        ForbiddenError => HttpResults.StatusCode(StatusCodes.Status403Forbidden),
        FailureError failure => new LoggedFailureHttpResult(failure),
    };

    private sealed class LoggedFailureHttpResult(FailureError failure) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            var logger = httpContext.RequestServices
                .GetService<ILoggerFactory>()
                ?.CreateLogger("Chalkboard.ResultFailure");

            logger?.LogError(
                "Result failure ({ErrorCode}) on {Method} {Path}: {Description}",
                failure.Code,
                httpContext.Request.Method,
                httpContext.Request.Path.Value ?? "/",
                failure.Description);

            httpContext.Items[FailureLoggedItemKey] = true;

            return HttpResults.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                detail: failure.Description)
                .ExecuteAsync(httpContext);
        }
    }

    private static Dictionary<string, string[]> CopyValidationErrors(
        IReadOnlyDictionary<string, IReadOnlyList<string>>? validationErrors)
    {
        if (validationErrors is null || validationErrors.Count == 0)
        {
            return new Dictionary<string, string[]>(StringComparer.Ordinal);
        }

        var copy = new Dictionary<string, string[]>(validationErrors.Count, StringComparer.Ordinal);
        foreach (var pair in validationErrors)
        {
            var messages = new string[pair.Value.Count];
            for (var index = 0; index < pair.Value.Count; index++)
            {
                messages[index] = pair.Value[index];
            }
            copy.Add(pair.Key, messages);
        }
        return copy;
    }
}
