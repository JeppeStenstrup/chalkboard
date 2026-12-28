using Chalkboard.Core.Auth;
using Chalkboard.Core.Common;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Auth;

public sealed class AuthService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    AuthOptions authOptions)
{
    public async Task<Result<UserAccountDto>> RegisterAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        var trimmed = username?.Trim() ?? string.Empty;
        if (trimmed.Length < 3 || trimmed.Length > 32 || !IsValidUsername(trimmed))
        {
            return Result.Failure<UserAccountDto>(
                Error.BadRequest(
                    "Auth.InvalidUsername",
                    "Username must be 3–32 characters and contain only letters, numbers, '.', '-', or '_'."));
        }

        if (string.IsNullOrEmpty(password) || password.Length < 8 || password.Length > 128)
        {
            return Result.Failure<UserAccountDto>(
                Error.BadRequest(
                    "Auth.WeakPassword",
                    "Password must be between 8 and 128 characters."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var normalized = trimmed.ToUpperInvariant();
        var exists = await dbContext.UserAccounts
            .AsNoTracking()
            .AnyAsync(u => u.NormalizedUsername == normalized, cancellationToken);

        if (exists)
        {
            return Result.Failure<UserAccountDto>(
                Error.Conflict("Auth.UsernameTaken", "That username is already taken."));
        }

        string role;
        if (!string.IsNullOrWhiteSpace(authOptions.AdminUsername))
        {
            var configuredAdmin = authOptions.AdminUsername.Trim().ToUpperInvariant();
            role = string.Equals(normalized, configuredAdmin, StringComparison.Ordinal)
                ? UserRoles.Admin
                : UserRoles.User;
        }
        else
        {
            var anyUsers = await dbContext.UserAccounts
                .AsNoTracking()
                .AnyAsync(cancellationToken);
            role = anyUsers ? UserRoles.User : UserRoles.Admin;
        }

        var entity = new UserAccountEntity
        {
            Username = trimmed,
            NormalizedUsername = normalized,
            PasswordHash = PasswordHashing.HashPassword(password),
            Role = role,
            CreatedUtc = DateTime.UtcNow
        };

        dbContext.UserAccounts.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(ToDto(entity));
    }

    public async Task<Result<UserAccountDto>> ValidateCredentialsAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return Result.Failure<UserAccountDto>(
                Error.Unauthorized("Auth.InvalidCredentials", "Invalid username or password."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var normalized = username.Trim().ToUpperInvariant();
        var entity = await dbContext.UserAccounts
            .FirstOrDefaultAsync(u => u.NormalizedUsername == normalized, cancellationToken);

        if (entity is null || !PasswordHashing.VerifyPassword(password, entity.PasswordHash))
        {
            return Result.Failure<UserAccountDto>(
                Error.Unauthorized("Auth.InvalidCredentials", "Invalid username or password."));
        }

        if (!string.IsNullOrWhiteSpace(authOptions.AdminUsername))
        {
            var configuredAdmin = authOptions.AdminUsername.Trim().ToUpperInvariant();
            if (string.Equals(entity.NormalizedUsername, configuredAdmin, StringComparison.Ordinal)
                && !string.Equals(entity.Role, UserRoles.Admin, StringComparison.Ordinal))
            {
                entity.Role = UserRoles.Admin;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        return Result.Success(ToDto(entity));
    }

    public async Task<UserAccountDto?> GetUserByIdAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.UserAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        return entity is null ? null : ToDto(entity);
    }

    public async Task<Result<IReadOnlyList<UserAccountDto>>> GetAllUsersAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var users = await dbContext.UserAccounts
            .AsNoTracking()
            .OrderBy(u => u.CreatedUtc)
            .ThenBy(u => u.Id)
            .Select(u => new UserAccountDto(u.Id, u.Username, u.Role, u.CreatedUtc))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<UserAccountDto>>(users);
    }

    public async Task<Result<UserAccountDto>> UpdateUserRoleAsync(
        int targetUserId,
        string newRole,
        CancellationToken cancellationToken = default)
    {
        if (!UserRoles.TryNormalize(newRole, out var normalizedRole))
        {
            return Result.Failure<UserAccountDto>(
                Error.BadRequest("Auth.InvalidRole", $"Role '{newRole}' is not valid."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.UserAccounts
            .FirstOrDefaultAsync(u => u.Id == targetUserId, cancellationToken);

        if (entity is null)
        {
            return Result.Failure<UserAccountDto>(
                Error.NotFound("Auth.UserNotFound", "User account not found."));
        }

        if (string.Equals(entity.Role, UserRoles.Admin, StringComparison.Ordinal)
            && !string.Equals(normalizedRole, UserRoles.Admin, StringComparison.Ordinal))
        {
            var adminCount = await dbContext.UserAccounts
                .CountAsync(u => u.Role == UserRoles.Admin, cancellationToken);

            if (adminCount <= 1)
            {
                return Result.Failure<UserAccountDto>(
                    Error.BadRequest("Auth.LastAdmin", "Cannot demote the last remaining Admin."));
            }
        }

        entity.Role = normalizedRole;
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(ToDto(entity));
    }

    public async Task EnsureBootstrapAdminAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(authOptions.AdminUsername))
            return;

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var configuredAdmin = authOptions.AdminUsername.Trim().ToUpperInvariant();
        var entity = await dbContext.UserAccounts
            .FirstOrDefaultAsync(u => u.NormalizedUsername == configuredAdmin, cancellationToken);

        if (entity is not null && !string.Equals(entity.Role, UserRoles.Admin, StringComparison.Ordinal))
        {
            entity.Role = UserRoles.Admin;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static bool IsValidUsername(string value)
    {
        foreach (var ch in value)
        {
            if (!(char.IsLetterOrDigit(ch) || ch is '.' or '-' or '_'))
                return false;
        }
        return true;
    }

    private static UserAccountDto ToDto(UserAccountEntity entity) =>
        new(entity.Id, entity.Username, entity.Role, entity.CreatedUtc);
}
