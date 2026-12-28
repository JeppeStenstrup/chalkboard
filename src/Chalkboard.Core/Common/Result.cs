namespace Chalkboard.Core.Common;

using System.Diagnostics.CodeAnalysis;

public readonly record struct Unit
{
    public static Unit Value => default;
}

public readonly record struct Success<TValue>(TValue Value);

public readonly record struct Failure<TError>(TError Error);

public union Result(Unit, Error)
{
    public bool IsSuccessful => this is Unit;
    public bool HasFailed => this is Error;

    public bool TryGetError(out Error error)
    {
        if (this is Error e)
        {
            error = e;
            return true;
        }

        error = default;
        return false;
    }

    public static Result Success() => Unit.Value;
    public static Result<TValue> Success<TValue>(TValue value) => Result<TValue>.Success(value);
    public static Result<TValue, TError> Success<TValue, TError>(TValue value) => Result<TValue, TError>.Success(value);
    public static Result Failure(Error error) => error;
    public static Result<TValue> Failure<TValue>(Error error) => Result<TValue>.Failure(error);
    public static Result<TValue, TError> Failure<TValue, TError>(TError error) => Result<TValue, TError>.Failure(error);

    public TOutput Match<TOutput>(Func<TOutput> onSuccess, Func<Error, TOutput> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Unit => onSuccess(),
            Error error => onFailure(error),
        };
    }

    public Task<TOutput> MatchAsync<TOutput>(Func<Task<TOutput>> onSuccess, Func<Error, Task<TOutput>> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Unit => onSuccess(),
            Error error => onFailure(error),
        };
    }

    public TOutput Handle<TOutput>(Func<TOutput> onSuccess, Func<Error, TOutput> onFailure) =>
        Match(onSuccess, onFailure);

    public void Handle(Action onSuccess, Action<Error> onFailure) =>
        Switch(onSuccess, onFailure);

    public Task HandleAsync(Func<Task> onSuccess, Func<Error, Task> onFailure) =>
        SwitchAsync(onSuccess, onFailure);

    public Task HandleAsync(Func<Task> onSuccess, Action<Error> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Unit => onSuccess(),
            Error error => ExecuteFailure(error, onFailure),
        };

        static Task ExecuteFailure(Error error, Action<Error> action)
        {
            action(error);
            return Task.CompletedTask;
        }
    }

    public void Switch(Action onSuccess, Action<Error> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        switch (this)
        {
            case Unit:
                onSuccess();
                break;
            case Error error:
                onFailure(error);
                break;
        }
    }

    public Task SwitchAsync(Func<Task> onSuccess, Func<Error, Task> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Unit => onSuccess(),
            Error error => onFailure(error),
        };
    }

    public Result Ensure(Func<bool> predicate, Error error)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return this switch
        {
            Unit => predicate() ? this : error,
            Error => this,
        };
    }

    public Result Ensure(Func<bool> predicate, Func<Error> errorFactory)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);

        return this switch
        {
            Unit => predicate() ? this : errorFactory(),
            Error => this,
        };
    }

    public async Task<Result> EnsureAsync(Func<Task<bool>> predicate, Error error)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return this switch
        {
            Unit => await predicate() ? this : error,
            Error => this,
        };
    }

    public async Task<Result> EnsureAsync(Func<Task<bool>> predicate, Func<Error> errorFactory)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);

        return this switch
        {
            Unit => await predicate() ? this : errorFactory(),
            Error => this,
        };
    }

    public Result<TNext> Map<TNext>(Func<TNext> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return this switch
        {
            Unit => Result<TNext>.Success(map()),
            Error error => Result<TNext>.Failure(error),
        };
    }

    public async Task<Result<TNext>> MapAsync<TNext>(Func<Task<TNext>> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return this switch
        {
            Unit => Result<TNext>.Success(await map()),
            Error error => Result<TNext>.Failure(error),
        };
    }

    public Result<TNext> Bind<TNext>(Func<Result<TNext>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return this switch
        {
            Unit => bind(),
            Error error => Result<TNext>.Failure(error),
        };
    }

    public Result Bind(Func<Result> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return this switch
        {
            Unit => bind(),
            Error error => error,
        };
    }

    public async Task<Result<TNext>> BindAsync<TNext>(Func<Task<Result<TNext>>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return this switch
        {
            Unit => await bind(),
            Error error => Result<TNext>.Failure(error),
        };
    }

    public async Task<Result> BindAsync(Func<Task<Result>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return this switch
        {
            Unit => await bind(),
            Error error => error,
        };
    }

    public Result Tap(Action onSuccess)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);

        if (this is Unit)
        {
            onSuccess();
        }

        return this;
    }

    public async Task<Result> TapAsync(Func<Task> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);

        if (this is Unit)
        {
            await onSuccess();
        }

        return this;
    }

    public Result OnSuccess(Action onSuccess) => Tap(onSuccess);

    public Task<Result> OnSuccessAsync(Func<Task> onSuccess) => TapAsync(onSuccess);

    public Result OnFailure(Action<Error> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onFailure);

        if (this is Error error)
        {
            onFailure(error);
        }

        return this;
    }

    public async Task<Result> OnFailureAsync(Func<Error, Task> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onFailure);

        if (this is Error error)
        {
            await onFailure(error);
        }

        return this;
    }
}

public union Result<TValue>(Success<TValue>, Error)
{
    public bool IsSuccessful => this is Success<TValue>;
    public bool HasFailed => this is Error;

    public bool TryGetValue([MaybeNullWhen(false)] out TValue value)
    {
        if (this is Success<TValue> success)
        {
            value = success.Value;
            return true;
        }

        value = default;
        return false;
    }

    public bool TryGetError(out Error error)
    {
        if (this is Error e)
        {
            error = e;
            return true;
        }

        error = default;
        return false;
    }

    public static Result<TValue> Success(TValue value) => new Success<TValue>(value);
    public static Result<TValue> Failure(Error error) => error;

    public static implicit operator Result<TValue>(TValue value) => new Success<TValue>(value);

    public TOutput Match<TOutput>(Func<TValue, TOutput> onSuccess, Func<Error, TOutput> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Success<TValue> success => onSuccess(success.Value),
            Error error => onFailure(error),
        };
    }

    public Task<TOutput> MatchAsync<TOutput>(Func<TValue, Task<TOutput>> onSuccess, Func<Error, Task<TOutput>> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Success<TValue> success => onSuccess(success.Value),
            Error error => onFailure(error),
        };
    }

    public TOutput Handle<TOutput>(Func<TValue, TOutput> onSuccess, Func<Error, TOutput> onFailure) =>
        Match(onSuccess, onFailure);

    public void Handle(Action<TValue> onSuccess, Action<Error> onFailure) =>
        Switch(onSuccess, onFailure);

    public Task HandleAsync(Func<TValue, Task> onSuccess, Func<Error, Task> onFailure) =>
        SwitchAsync(onSuccess, onFailure);

    public Task HandleAsync(Func<TValue, Task> onSuccess, Action<Error> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Success<TValue> success => onSuccess(success.Value),
            Error error => ExecuteFailure(error, onFailure),
        };

        static Task ExecuteFailure(Error error, Action<Error> action)
        {
            action(error);
            return Task.CompletedTask;
        }
    }

    public void Switch(Action<TValue> onSuccess, Action<Error> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        switch (this)
        {
            case Success<TValue> success:
                onSuccess(success.Value);
                break;
            case Error error:
                onFailure(error);
                break;
        }
    }

    public Task SwitchAsync(Func<TValue, Task> onSuccess, Func<Error, Task> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Success<TValue> success => onSuccess(success.Value),
            Error error => onFailure(error),
        };
    }

    public Result<TValue> Ensure(Func<TValue, bool> predicate, Error error)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return this switch
        {
            Success<TValue> success => predicate(success.Value) ? this : error,
            Error => this,
        };
    }

    public Result<TValue> Ensure(Func<TValue, bool> predicate, Func<TValue, Error> errorFactory)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);

        return this switch
        {
            Success<TValue> success => predicate(success.Value) ? this : errorFactory(success.Value),
            Error => this,
        };
    }

    public async Task<Result<TValue>> EnsureAsync(Func<TValue, Task<bool>> predicate, Error error)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return this switch
        {
            Success<TValue> success => await predicate(success.Value) ? this : error,
            Error => this,
        };
    }

    public async Task<Result<TValue>> EnsureAsync(Func<TValue, Task<bool>> predicate, Func<TValue, Error> errorFactory)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);

        return this switch
        {
            Success<TValue> success => await predicate(success.Value) ? this : errorFactory(success.Value),
            Error => this,
        };
    }

    public Result<TNext> Map<TNext>(Func<TValue, TNext> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return this switch
        {
            Success<TValue> success => Result<TNext>.Success(map(success.Value)),
            Error error => Result<TNext>.Failure(error),
        };
    }

    public async Task<Result<TNext>> MapAsync<TNext>(Func<TValue, Task<TNext>> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return this switch
        {
            Success<TValue> success => Result<TNext>.Success(await map(success.Value)),
            Error error => Result<TNext>.Failure(error),
        };
    }

    public Result<TNext> Bind<TNext>(Func<TValue, Result<TNext>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return this switch
        {
            Success<TValue> success => bind(success.Value),
            Error error => Result<TNext>.Failure(error),
        };
    }

    public Result Bind(Func<TValue, Result> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return this switch
        {
            Success<TValue> success => bind(success.Value),
            Error error => error,
        };
    }

    public async Task<Result<TNext>> BindAsync<TNext>(Func<TValue, Task<Result<TNext>>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return this switch
        {
            Success<TValue> success => await bind(success.Value),
            Error error => Result<TNext>.Failure(error),
        };
    }

    public async Task<Result> BindAsync(Func<TValue, Task<Result>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return this switch
        {
            Success<TValue> success => await bind(success.Value),
            Error error => error,
        };
    }

    public Result<TValue> Tap(Action<TValue> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);

        if (this is Success<TValue> success)
        {
            onSuccess(success.Value);
        }

        return this;
    }

    public async Task<Result<TValue>> TapAsync(Func<TValue, Task> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);

        if (this is Success<TValue> success)
        {
            await onSuccess(success.Value);
        }

        return this;
    }

    public Result<TValue> OnSuccess(Action<TValue> onSuccess) => Tap(onSuccess);

    public Task<Result<TValue>> OnSuccessAsync(Func<TValue, Task> onSuccess) => TapAsync(onSuccess);

    public Result<TValue> OnFailure(Action<Error> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onFailure);

        if (this is Error error)
        {
            onFailure(error);
        }

        return this;
    }

    public async Task<Result<TValue>> OnFailureAsync(Func<Error, Task> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onFailure);

        if (this is Error error)
        {
            await onFailure(error);
        }

        return this;
    }

    public Result ToResult() => this switch
    {
        Success<TValue> => Result.Success(),
        Error error => error,
    };
}

public union Result<TValue, TError>(Success<TValue>, Failure<TError>)
{
    public bool IsSuccessful => this is Success<TValue>;
    public bool HasFailed => this is Failure<TError>;

    public bool TryGetValue([MaybeNullWhen(false)] out TValue value)
    {
        if (this is Success<TValue> success)
        {
            value = success.Value;
            return true;
        }

        value = default;
        return false;
    }

    public bool TryGetError([MaybeNullWhen(false)] out TError error)
    {
        if (this is Failure<TError> failure)
        {
            error = failure.Error;
            return true;
        }

        error = default;
        return false;
    }

    public static Result<TValue, TError> Success(TValue value) => new Success<TValue>(value);
    public static Result<TValue, TError> Failure(TError error) => new Failure<TError>(error);

    public TOutput Match<TOutput>(Func<TValue, TOutput> onSuccess, Func<TError, TOutput> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Success<TValue> success => onSuccess(success.Value),
            Failure<TError> failure => onFailure(failure.Error),
        };
    }

    public Task<TOutput> MatchAsync<TOutput>(Func<TValue, Task<TOutput>> onSuccess, Func<TError, Task<TOutput>> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Success<TValue> success => onSuccess(success.Value),
            Failure<TError> failure => onFailure(failure.Error),
        };
    }

    public TOutput Handle<TOutput>(Func<TValue, TOutput> onSuccess, Func<TError, TOutput> onFailure) =>
        Match(onSuccess, onFailure);

    public void Handle(Action<TValue> onSuccess, Action<TError> onFailure) =>
        Switch(onSuccess, onFailure);

    public Task HandleAsync(Func<TValue, Task> onSuccess, Func<TError, Task> onFailure) =>
        SwitchAsync(onSuccess, onFailure);

    public void Switch(Action<TValue> onSuccess, Action<TError> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        switch (this)
        {
            case Success<TValue> success:
                onSuccess(success.Value);
                break;
            case Failure<TError> failure:
                onFailure(failure.Error);
                break;
        }
    }

    public Task SwitchAsync(Func<TValue, Task> onSuccess, Func<TError, Task> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Success<TValue> success => onSuccess(success.Value),
            Failure<TError> failure => onFailure(failure.Error),
        };
    }

    public Result<TValue, TError> Ensure(Func<TValue, bool> predicate, TError error)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return this switch
        {
            Success<TValue> success => predicate(success.Value) ? this : Failure(error),
            Failure<TError> => this,
        };
    }

    public Result<TValue, TError> Ensure(Func<TValue, bool> predicate, Func<TValue, TError> errorFactory)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);

        return this switch
        {
            Success<TValue> success => predicate(success.Value) ? this : Failure(errorFactory(success.Value)),
            Failure<TError> => this,
        };
    }

    public async Task<Result<TValue, TError>> EnsureAsync(Func<TValue, Task<bool>> predicate, TError error)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return this switch
        {
            Success<TValue> success => await predicate(success.Value) ? this : Failure(error),
            Failure<TError> => this,
        };
    }

    public async Task<Result<TValue, TError>> EnsureAsync(Func<TValue, Task<bool>> predicate, Func<TValue, TError> errorFactory)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);

        return this switch
        {
            Success<TValue> success => await predicate(success.Value) ? this : Failure(errorFactory(success.Value)),
            Failure<TError> => this,
        };
    }

    public Result<TNext, TError> Map<TNext>(Func<TValue, TNext> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return this switch
        {
            Success<TValue> success => Result<TNext, TError>.Success(map(success.Value)),
            Failure<TError> failure => Result<TNext, TError>.Failure(failure.Error),
        };
    }

    public async Task<Result<TNext, TError>> MapAsync<TNext>(Func<TValue, Task<TNext>> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return this switch
        {
            Success<TValue> success => Result<TNext, TError>.Success(await map(success.Value)),
            Failure<TError> failure => Result<TNext, TError>.Failure(failure.Error),
        };
    }

    public Result<TValue, TNextError> MapError<TNextError>(Func<TError, TNextError> mapError)
    {
        ArgumentNullException.ThrowIfNull(mapError);

        return this switch
        {
            Success<TValue> success => Result<TValue, TNextError>.Success(success.Value),
            Failure<TError> failure => Result<TValue, TNextError>.Failure(mapError(failure.Error)),
        };
    }

    public Result<TNext, TError> Bind<TNext>(Func<TValue, Result<TNext, TError>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return this switch
        {
            Success<TValue> success => bind(success.Value),
            Failure<TError> failure => Result<TNext, TError>.Failure(failure.Error),
        };
    }

    public async Task<Result<TNext, TError>> BindAsync<TNext>(Func<TValue, Task<Result<TNext, TError>>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return this switch
        {
            Success<TValue> success => await bind(success.Value),
            Failure<TError> failure => Result<TNext, TError>.Failure(failure.Error),
        };
    }

    public Result<TValue, TError> Tap(Action<TValue> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);

        if (this is Success<TValue> success)
        {
            onSuccess(success.Value);
        }

        return this;
    }

    public async Task<Result<TValue, TError>> TapAsync(Func<TValue, Task> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);

        if (this is Success<TValue> success)
        {
            await onSuccess(success.Value);
        }

        return this;
    }

    public Result<TValue, TError> OnSuccess(Action<TValue> onSuccess) => Tap(onSuccess);

    public Task<Result<TValue, TError>> OnSuccessAsync(Func<TValue, Task> onSuccess) => TapAsync(onSuccess);

    public Result<TValue, TError> OnFailure(Action<TError> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onFailure);

        if (this is Failure<TError> failure)
        {
            onFailure(failure.Error);
        }

        return this;
    }

    public async Task<Result<TValue, TError>> OnFailureAsync(Func<TError, Task> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onFailure);

        if (this is Failure<TError> failure)
        {
            await onFailure(failure.Error);
        }

        return this;
    }
}
