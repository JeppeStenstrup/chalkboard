using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Settings;

public sealed record SettingsTeamOption(
    int TeamId,
    string Abbreviation,
    string FullName,
    string Nickname);

public sealed record SettingsPlayerOption(
    int PlayerId,
    string PlayerName,
    string TeamAbbreviation);

public sealed record UserSettingsDto(
    string FavoriteTeamAbbreviation,
    string FavoriteTeamNickname,
    string FavoriteTeamFullName,
    IReadOnlyList<int> FavoritePlayerIds,
    bool Use24HourClock,
    string TimeZoneId,
    DateTime UpdatedUtc);

public sealed class UserSettingsService(
    ChalkboardDbContext dbContext,
    ChalkboardPreferences preferences)
{
    private const int SingletonRowId = 1;

    public async Task<Result<UserSettingsDto>> GetSettingsAsync(
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.UserSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == SingletonRowId, cancellationToken);

        var abbr = !string.IsNullOrWhiteSpace(entity?.FavoriteTeamAbbreviation)
            ? entity.FavoriteTeamAbbreviation.Trim().ToUpperInvariant()
            : preferences.DefaultTeamAbbreviation;

        var playerIds = ParsePlayerIds(entity?.FavoritePlayerIdsJson);
        var team = await dbContext.Teams
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Abbreviation == abbr, cancellationToken);

        var nickname = team?.Nickname ?? abbr;
        var fullName = team?.FullName ?? abbr;
        var use24Hour = entity?.Use24HourClock ?? preferences.Use24HourClock;
        var timeZoneId = !string.IsNullOrWhiteSpace(entity?.TimeZoneId)
            ? entity.TimeZoneId.Trim()
            : preferences.TimeZoneId;

        ApplyToPreferences(abbr, nickname, fullName, playerIds, use24Hour, timeZoneId);

        return Result.Success(new UserSettingsDto(
            FavoriteTeamAbbreviation: abbr,
            FavoriteTeamNickname: nickname,
            FavoriteTeamFullName: fullName,
            FavoritePlayerIds: playerIds,
            Use24HourClock: use24Hour,
            TimeZoneId: timeZoneId,
            UpdatedUtc: entity?.UpdatedUtc ?? DateTime.UtcNow));
    }

    public async Task<Result<UserSettingsDto>> SaveSettingsAsync(
        string favoriteTeamAbbreviation,
        IReadOnlyCollection<int> favoritePlayerIds,
        bool? use24HourClock = null,
        string? timeZoneId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(favoriteTeamAbbreviation))
        {
            return Result.Failure<UserSettingsDto>(
                Error.BadRequest("Settings.InvalidTeam", "A favorite team abbreviation is required."));
        }

        var abbr = favoriteTeamAbbreviation.Trim().ToUpperInvariant();
        var team = await dbContext.Teams
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Abbreviation == abbr, cancellationToken);

        var normalizedIds = favoritePlayerIds
            .Where(id => id > 0)
            .Distinct()
            .OrderBy(id => id)
            .ToList();

        var idsJson = JsonSerializer.Serialize(normalizedIds);
        var now = DateTime.UtcNow;

        var entity = await dbContext.UserSettings
            .FirstOrDefaultAsync(x => x.Id == SingletonRowId, cancellationToken);

        var resolved24Hour = use24HourClock ?? entity?.Use24HourClock ?? preferences.Use24HourClock;
        var resolvedTz = !string.IsNullOrWhiteSpace(timeZoneId)
            ? timeZoneId.Trim()
            : (!string.IsNullOrWhiteSpace(entity?.TimeZoneId) ? entity.TimeZoneId : preferences.TimeZoneId);

        if (entity is null)
        {
            entity = new UserSettingsEntity
            {
                Id = SingletonRowId,
                FavoriteTeamAbbreviation = abbr,
                FavoritePlayerIdsJson = idsJson,
                Use24HourClock = resolved24Hour,
                TimeZoneId = resolvedTz,
                UpdatedUtc = now
            };
            dbContext.UserSettings.Add(entity);
        }
        else
        {
            entity.FavoriteTeamAbbreviation = abbr;
            entity.FavoritePlayerIdsJson = idsJson;
            entity.Use24HourClock = resolved24Hour;
            entity.TimeZoneId = resolvedTz;
            entity.UpdatedUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var nickname = team?.Nickname ?? abbr;
        var fullName = team?.FullName ?? abbr;
        ApplyToPreferences(abbr, nickname, fullName, normalizedIds, resolved24Hour, resolvedTz);

        return Result.Success(new UserSettingsDto(
            FavoriteTeamAbbreviation: abbr,
            FavoriteTeamNickname: nickname,
            FavoriteTeamFullName: fullName,
            FavoritePlayerIds: normalizedIds,
            Use24HourClock: resolved24Hour,
            TimeZoneId: resolvedTz,
            UpdatedUtc: now));
    }

    public async Task<Result<IReadOnlyList<SettingsTeamOption>>> GetTeamOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var teams = await dbContext.Teams
            .AsNoTracking()
            .OrderBy(t => t.FullName)
            .Select(t => new SettingsTeamOption(t.TeamId, t.Abbreviation, t.FullName, t.Nickname))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SettingsTeamOption>>(teams);
    }

    public async Task<Result<IReadOnlyList<SettingsPlayerOption>>> GetPlayerOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var latestSeason = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .OrderByDescending(x => x.Season)
            .Select(x => x.Season)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(latestSeason))
        {
            var fromStats = await dbContext.PlayerSeasonStats
                .AsNoTracking()
                .Where(x => x.Season == latestSeason)
                .OrderByDescending(x => x.Pts)
                .ThenBy(x => x.PlayerName)
                .Select(x => new SettingsPlayerOption(x.PlayerId, x.PlayerName, x.TeamAbbreviation))
                .ToListAsync(cancellationToken);

            return Result.Success<IReadOnlyList<SettingsPlayerOption>>(fromStats);
        }

        var fromPlayers = await dbContext.Players
            .AsNoTracking()
            .OrderBy(p => p.FullName)
            .Select(p => new SettingsPlayerOption(p.PlayerId, p.FullName, p.TeamAbbreviation ?? ""))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SettingsPlayerOption>>(fromPlayers);
    }

    private void ApplyToPreferences(
        string abbr,
        string nickname,
        string fullName,
        IReadOnlyList<int> playerIds,
        bool use24HourClock,
        string timeZoneId)
    {
        preferences.DefaultTeamAbbreviation = abbr;
        preferences.FavoriteTeamNickname = nickname;
        preferences.FavoriteTeamFullName = fullName;
        preferences.FavoritePlayerIds = new HashSet<int>(playerIds);
        preferences.Use24HourClock = use24HourClock;
        preferences.TimeZoneId = timeZoneId;
    }

    private static List<int> ParsePlayerIds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<int>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
