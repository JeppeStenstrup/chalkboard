using Chalkboard.Core.Auth;

namespace Chalkboard.Data.Entities;

public sealed class UserAccountEntity
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string NormalizedUsername { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = UserRoles.User;
    public DateTime CreatedUtc { get; set; }

    public UserSettingsEntity? Settings { get; set; }
}
