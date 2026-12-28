using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Chalkboard.Core.Common;

public sealed record AppBuildInfo(
    string Version,
    string? ReleaseStage,
    string InformationalVersion,
    string CommitSha,
    string ShortCommitSha,
    string GitBranch,
    DateTime? BuildTimestampUtc,
    DateTime ProcessStartedUtc,
    string FrameworkDescription,
    string OsArchitecture,
    string EnvironmentName,
    string MachineName)
{
    public string DisplayVersion => $"v{Version}";

    public string? CommitUrl =>
        !string.IsNullOrWhiteSpace(CommitSha)
        && !string.Equals(CommitSha, "local", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(CommitSha, "unknown", StringComparison.OrdinalIgnoreCase)
            ? $"{AppIdentity.RepositoryUrl}/commit/{CommitSha}"
            : null;
}

public static class AppIdentity
{
    public const string Name = "Weakside";
    public const string Monogram = "WS";
    public const string? ReleaseStage = "Beta";
    public const string RepositoryUrl = "https://github.com/JeppeStenstrup/chalkboard";
    public const string NbaSubtitle = "NBA Visual Intelligence";
    public const string NhlSubtitle = "NHL Rink Intelligence";

    private static readonly DateTime ProcessStartedUtc = DateTime.UtcNow;

    public static string FormatPageTitle(string pageTitle) => $"{pageTitle} — {Name}";

    public static string GetSubtitle(SportKind sport) =>
        sport == SportKind.Nhl ? NhlSubtitle : NbaSubtitle;

    public static AppBuildInfo GetBuildInfo(Assembly? assembly = null, string? environmentName = null)
    {
        var target = assembly ?? Assembly.GetEntryAssembly() ?? typeof(AppIdentity).Assembly;
        var metadata = target
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .GroupBy(a => a.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Value ?? string.Empty, StringComparer.OrdinalIgnoreCase);

        var infoVersion = target
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        var version = metadata.TryGetValue("AppVersion", out var v) && !string.IsNullOrWhiteSpace(v)
            ? v.Trim()
            : (infoVersion?.Split('+', 2)[0] ?? "2026.12.1");

        var rawSha = metadata.TryGetValue("CommitSha", out var sha) && !string.IsNullOrWhiteSpace(sha)
            ? sha.Trim()
            : ExtractShaFromInformationalVersion(infoVersion);

        var commitSha = string.IsNullOrWhiteSpace(rawSha) || string.Equals(rawSha, "unknown", StringComparison.OrdinalIgnoreCase)
            ? "local"
            : rawSha;

        var shortSha = commitSha.Length >= 7 && !string.Equals(commitSha, "local", StringComparison.OrdinalIgnoreCase)
            ? commitSha[..7]
            : commitSha;

        var branch = metadata.TryGetValue("GitBranch", out var br) && !string.IsNullOrWhiteSpace(br)
            ? br.Trim()
            : "local";

        DateTime? buildTimestampUtc = null;
        if (metadata.TryGetValue("BuildTimestampUtc", out var builtRaw)
            && !string.IsNullOrWhiteSpace(builtRaw)
            && DateTime.TryParse(
                builtRaw.Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out var parsedUtc))
        {
            buildTimestampUtc = parsedUtc;
        }

        var fullInformational = !string.IsNullOrWhiteSpace(infoVersion)
            ? infoVersion
            : (string.Equals(shortSha, "local", StringComparison.OrdinalIgnoreCase) ? version : $"{version}+{shortSha}");

        var envName = !string.IsNullOrWhiteSpace(environmentName)
            ? environmentName
            : Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
              ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
              ?? "Production";

        return new AppBuildInfo(
            Version: version,
            ReleaseStage: ReleaseStage,
            InformationalVersion: fullInformational,
            CommitSha: commitSha,
            ShortCommitSha: shortSha,
            GitBranch: branch,
            BuildTimestampUtc: buildTimestampUtc,
            ProcessStartedUtc: ProcessStartedUtc,
            FrameworkDescription: RuntimeInformation.FrameworkDescription,
            OsArchitecture: $"{RuntimeInformation.OSDescription.Trim()} ({RuntimeInformation.ProcessArchitecture})",
            EnvironmentName: envName,
            MachineName: Environment.MachineName);
    }

    private static string? ExtractShaFromInformationalVersion(string? infoVersion)
    {
        if (string.IsNullOrWhiteSpace(infoVersion))
            return null;

        var plusIdx = infoVersion.IndexOf('+');
        return plusIdx >= 0 && plusIdx + 1 < infoVersion.Length
            ? infoVersion[(plusIdx + 1)..].Trim()
            : null;
    }
}
