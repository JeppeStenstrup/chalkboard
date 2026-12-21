namespace Chalkboard.Core.Common;

using System.Collections.ObjectModel;

public sealed record FailureError(string Code, string Description);

public sealed record ValidationError(
    string Code,
    string Description,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Errors);

public sealed record BadRequestError(string Code, string Description);

public sealed record NotFoundError(string Code, string Description);

public sealed record ConflictError(string Code, string Description);

public sealed record UnauthorizedError(string Code, string Description);

public sealed record ForbiddenError(string Code, string Description);

public union Error(
    FailureError,
    ValidationError,
    BadRequestError,
    NotFoundError,
    ConflictError,
    UnauthorizedError,
    ForbiddenError)
{
    public const string DefaultValidationCode = "Validation.Failed";
    public const string DefaultValidationDescription = "One or more validation errors occurred.";

    public string Code => this switch
    {
        FailureError e => e.Code,
        ValidationError e => e.Code,
        BadRequestError e => e.Code,
        NotFoundError e => e.Code,
        ConflictError e => e.Code,
        UnauthorizedError e => e.Code,
        ForbiddenError e => e.Code,
    };

    public string Description => this switch
    {
        FailureError e => e.Description,
        ValidationError e => e.Description,
        BadRequestError e => e.Description,
        NotFoundError e => e.Description,
        ConflictError e => e.Description,
        UnauthorizedError e => e.Description,
        ForbiddenError e => e.Description,
    };

    public ErrorType Type => this switch
    {
        FailureError => ErrorType.Failure,
        ValidationError => ErrorType.Validation,
        BadRequestError => ErrorType.BadRequest,
        NotFoundError => ErrorType.NotFound,
        ConflictError => ErrorType.Conflict,
        UnauthorizedError => ErrorType.Unauthorized,
        ForbiddenError => ErrorType.Forbidden,
    };

    public static Error Failure(string code, string description) =>
        new FailureError(ValidateCode(code), ValidateDescription(description));

    public static Error Validation(IReadOnlyDictionary<string, string[]> validationErrors) =>
        Validation(DefaultValidationCode, DefaultValidationDescription, validationErrors);

    public static Error Validation(
        string code,
        string description,
        IReadOnlyDictionary<string, string[]> validationErrors) =>
        new ValidationError(
            ValidateCode(code),
            ValidateDescription(description),
            CloneValidationErrors(validationErrors));

    public static Error BadRequest(string code, string description) =>
        new BadRequestError(ValidateCode(code), ValidateDescription(description));

    public static Error NotFound(string code, string description) =>
        new NotFoundError(ValidateCode(code), ValidateDescription(description));

    public static Error Conflict(string code, string description) =>
        new ConflictError(ValidateCode(code), ValidateDescription(description));

    public static Error Unauthorized(string code, string description) =>
        new UnauthorizedError(ValidateCode(code), ValidateDescription(description));

    public static Error Forbidden(string code, string description) =>
        new ForbiddenError(ValidateCode(code), ValidateDescription(description));

    private static string ValidateCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("An error code is required.", nameof(code));
        }

        return code;
    }

    private static string ValidateDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("An error description is required.", nameof(description));
        }

        return description;
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> CloneValidationErrors(
        IReadOnlyDictionary<string, string[]> validationErrors)
    {
        ArgumentNullException.ThrowIfNull(validationErrors);

        if (validationErrors.Count == 0)
        {
            throw new ArgumentException("At least one validation error is required.", nameof(validationErrors));
        }

        var clone = new Dictionary<string, IReadOnlyList<string>>(validationErrors.Count, StringComparer.Ordinal);
        foreach (var pair in validationErrors)
        {
            if (pair.Key is null)
            {
                throw new ArgumentException("Validation error keys cannot be null.", nameof(validationErrors));
            }

            if (pair.Value is null || pair.Value.Length == 0)
            {
                throw new ArgumentException($"Validation error '{pair.Key}' must contain at least one message.", nameof(validationErrors));
            }

            var messages = new string[pair.Value.Length];
            for (var index = 0; index < pair.Value.Length; index++)
            {
                var message = pair.Value[index];
                if (message is null)
                {
                    throw new ArgumentException($"Validation error '{pair.Key}' contains a null message.", nameof(validationErrors));
                }

                messages[index] = message;
            }

            clone.Add(pair.Key, new ReadOnlyCollection<string>(messages));
        }

        return new ReadOnlyDictionary<string, IReadOnlyList<string>>(clone);
    }
}
