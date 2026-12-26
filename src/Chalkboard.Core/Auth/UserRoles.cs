namespace Chalkboard.Core.Auth;

public static class UserRoles
{
    public const string User = "User";
    public const string Admin = "Admin";

    public static bool TryNormalize(string? role, out string normalized)
    {
        if (string.Equals(role?.Trim(), Admin, StringComparison.OrdinalIgnoreCase))
        {
            normalized = Admin;
            return true;
        }

        if (string.Equals(role?.Trim(), User, StringComparison.OrdinalIgnoreCase))
        {
            normalized = User;
            return true;
        }

        normalized = string.Empty;
        return false;
    }
}
