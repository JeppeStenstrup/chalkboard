using Chalkboard.Core.Auth;
using Chalkboard.Core.Common;
using Chalkboard.Data.Auth;
using Mediator;

namespace Chalkboard.Application.Features.Auth;

public sealed record ValidateCredentialsQuery(string Username, string Password) : IQuery<Result<UserAccountDto>>;

public sealed class ValidateCredentialsQueryHandler(AuthService authService)
    : IQueryHandler<ValidateCredentialsQuery, Result<UserAccountDto>>
{
    public async ValueTask<Result<UserAccountDto>> Handle(
        ValidateCredentialsQuery query,
        CancellationToken cancellationToken) =>
        await authService.ValidateCredentialsAsync(query.Username, query.Password, cancellationToken);
}

public sealed record RegisterUserCommand(string Username, string Password) : ICommand<Result<UserAccountDto>>;

public sealed class RegisterUserCommandHandler(AuthService authService)
    : ICommandHandler<RegisterUserCommand, Result<UserAccountDto>>
{
    public async ValueTask<Result<UserAccountDto>> Handle(
        RegisterUserCommand command,
        CancellationToken cancellationToken) =>
        await authService.RegisterAsync(command.Username, command.Password, cancellationToken);
}

public sealed record GetUserByIdQuery(int UserId) : IQuery<Result<UserAccountDto?>>;

public sealed class GetUserByIdQueryHandler(AuthService authService)
    : IQueryHandler<GetUserByIdQuery, Result<UserAccountDto?>>
{
    public async ValueTask<Result<UserAccountDto?>> Handle(
        GetUserByIdQuery query,
        CancellationToken cancellationToken)
    {
        var user = await authService.GetUserByIdAsync(query.UserId, cancellationToken);
        return Result.Success(user);
    }
}
