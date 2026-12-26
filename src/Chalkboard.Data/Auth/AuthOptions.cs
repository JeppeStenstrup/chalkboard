namespace Chalkboard.Data.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Chalkboard";

    public string? AdminUsername { get; set; }
    public string? DataProtectionKeysDir { get; set; }
}
