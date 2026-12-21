namespace Chalkboard.Core.Infrastructure;

using System.Data.Common;

public static class DatabasePathResolver
{
    private static readonly string[] DataSourceKeys = ["Data Source", "DataSource", "Filename"];

    public static string ResolveConnectionString(
        string? configured,
        string defaultFileName = "chalkboard.db",
        bool createDirectory = true)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return BuildConnectionString(ResolveFilePath(null, defaultFileName, createDirectory));
        }

        if (TryParseConnectionString(configured, out var builder, out var rawDataSource))
        {
            if (IsSpecialSqliteDataSource(rawDataSource) || IsInMemoryMode(builder))
            {
                return configured;
            }

            foreach (var key in DataSourceKeys)
            {
                builder.Remove(key);
            }

            builder["Data Source"] = ResolveFilePath(rawDataSource, defaultFileName, createDirectory);
            return builder.ConnectionString;
        }

        return BuildConnectionString(ResolveFilePath(configured, defaultFileName, createDirectory));
    }

    public static string ResolvePath(
        string? configuredPath,
        string defaultFileName = "chalkboard.db",
        bool createDirectory = true)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath)
            && TryParseConnectionString(configuredPath, out var builder, out var rawDataSource))
        {
            if (IsInMemoryMode(builder))
            {
                return rawDataSource;
            }

            return ResolveFilePath(rawDataSource, defaultFileName, createDirectory);
        }

        return ResolveFilePath(configuredPath, defaultFileName, createDirectory);
    }

    public static string? FindRepositoryRoot(string? startDirectory = null)
    {
        var current = new DirectoryInfo(startDirectory ?? Directory.GetCurrentDirectory());
        while (current is not null
            && !File.Exists(Path.Combine(current.FullName, "Chalkboard.slnx"))
            && !Directory.Exists(Path.Combine(current.FullName, ".git"))
            && !File.Exists(Path.Combine(current.FullName, ".git")))
        {
            current = current.Parent;
        }

        return current?.FullName;
    }

    private static string ResolveFilePath(string? configuredPath, string defaultFileName, bool createDirectory)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath) && IsSpecialSqliteDataSource(configuredPath))
        {
            return configuredPath.Trim();
        }

        if (!string.IsNullOrWhiteSpace(configuredPath) && Path.IsPathRooted(configuredPath))
        {
            EnsureParentDirectory(configuredPath, createDirectory);
            return configuredPath;
        }

        var relativePath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine("data", defaultFileName)
            : configuredPath;

        var baseDir = FindRepositoryRoot() ?? Directory.GetCurrentDirectory();
        var fullPath = Path.GetFullPath(Path.Combine(baseDir, relativePath));
        EnsureParentDirectory(fullPath, createDirectory);
        return fullPath;
    }

    private static void EnsureParentDirectory(string filePath, bool createDirectory)
    {
        if (!createDirectory)
        {
            return;
        }

        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    private static string BuildConnectionString(string dataSource)
    {
        return new DbConnectionStringBuilder
        {
            ["Data Source"] = dataSource
        }.ConnectionString;
    }

    private static bool TryParseConnectionString(
        string value,
        out DbConnectionStringBuilder builder,
        out string rawDataSource)
    {
        builder = null!;
        rawDataSource = string.Empty;

        if (!value.Contains('='))
        {
            return false;
        }

        try
        {
            var parsed = new DbConnectionStringBuilder { ConnectionString = value };
            string? lastKey = null;
            foreach (string key in parsed.Keys)
            {
                if (DataSourceKeys.Any(candidate => key.Equals(candidate, StringComparison.OrdinalIgnoreCase)))
                {
                    lastKey = key;
                }
            }

            if (lastKey is null)
            {
                return false;
            }

            builder = parsed;
            if (parsed.TryGetValue(lastKey, out var rawValue))
            {
                rawDataSource = Convert.ToString(rawValue)?.Trim() ?? string.Empty;
            }

            return true;
        }
        catch (ArgumentException)
        {
            // Treat malformed key=value strings as raw file paths.
        }

        return false;
    }

    private static bool IsInMemoryMode(DbConnectionStringBuilder builder)
    {
        return builder.TryGetValue("Mode", out var mode)
            && string.Equals(Convert.ToString(mode)?.Trim(), "Memory", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSpecialSqliteDataSource(string dataSource)
    {
        var trimmed = dataSource.Trim();
        return trimmed.Equals(":memory:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("file:", StringComparison.OrdinalIgnoreCase);
    }
}
