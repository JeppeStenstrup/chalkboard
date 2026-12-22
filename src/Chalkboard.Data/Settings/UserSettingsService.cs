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

        ApplyToPreferences(abbr, nickname, fullName, playerIds);

        return Result.Success(new UserSettingsDto(
            FavoriteTeamAbbreviation: abbr,
            FavoriteTeamNickname: nickname,
            FavoriteTeamFullName: fullName,
            FavoritePlayerIds: playerIds,
            UpdatedUtc: entity?.UpdatedUtc ?? DateTime.UtcNow));
    }

    public async Task<Result<UserSettingsDto>> SaveSettingsAsync(
        string favoriteTeamAbbreviation,
        IReadOnlyCollection<int> favoritePlayerIds,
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

        if (entity is null)
        {
            entity = new UserSettingsEntity
            {
                Id = SingletonRowId,
                FavoriteTeamAbbreviation = abbr,
                FavoritePlayerIdsJson = idsJson,
                UpdatedUtc = now
            };
            dbContext.UserSettings.Add(entity);
        }
        else
        {
            entity.FavoriteTeamAbbreviation = abbr;
            entity.FavoritePlayerIdsJson = idsJson;
            entity.UpdatedUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var nickname = team?.Nickname ?? abbr;
        var fullName = team?.FullName ?? abbr;
        ApplyToPreferences(abbr, nickname, fullName, normalizedIds);

        return Result.Success(new UserSettingsDto(
            FavoriteTeamAbbreviation: abbr,
            FavoriteTeamNickname: nickname,
            FavoriteTeamFullName: fullName,
            FavoritePlayerIds: normalizedIds,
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
        IReadOnlyList<int> playerIds)
    {
        preferences.DefaultTeamAbbreviation = abbr;
        preferences.FavoriteTeamNickname = nickname;
        preferences.FavoriteTeamFullName = fullName;
        preferences.FavoritePlayerIds = new HashSet<int>(playerIds);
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
