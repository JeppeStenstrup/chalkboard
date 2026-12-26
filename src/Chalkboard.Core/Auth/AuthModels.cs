namespace Chalkboard.Core.Auth;

public sealed record UserAccountDto(
    int Id,
    string Username,
    string Role,
    DateTime CreatedUtc);
