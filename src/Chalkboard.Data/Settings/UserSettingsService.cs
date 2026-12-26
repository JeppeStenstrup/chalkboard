using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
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
    SportKind FavoriteSport,
    string FavoriteTeamAbbreviation,
    string FavoriteTeamNickname,
    string FavoriteTeamFullName,
    IReadOnlyList<int> FavoritePlayerIds,
    string FavoriteNhlTeamAbbreviation,
    string FavoriteNhlTeamNickname,
    string FavoriteNhlTeamFullName,
    IReadOnlyList<int> FavoriteNhlPlayerIds,
    bool Use24HourClock,
    string TimeZoneId,
    DateTime UpdatedUtc,
    TonightSlateLayout TonightSlateLayout = TonightSlateLayout.FavoriteSpotlight);

public sealed class UserSettingsService(
    ChalkboardDbContext dbContext,
    ChalkboardPreferences preferences)
{
    public async Task<Result<UserSettingsDto>> GetSettingsAsync(
        int? userId = null,
        CancellationToken cancellationToken = default)
    {
        UserSettingsEntity? entity = null;
        if (userId is > 0)
        {
            entity = await dbContext.UserSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.UserId == userId.Value, cancellationToken);
        }

        var favSport = SportKindExtensions.ParseOrDefault(entity?.FavoriteSport, preferences.FavoriteSport);

        var abbr = !string.IsNullOrWhiteSpace(entity?.FavoriteTeamAbbreviation)
            ? entity.FavoriteTeamAbbreviation.Trim().ToUpperInvariant()
            : preferences.DefaultTeamAbbreviation;
        var playerIds = ParsePlayerIds(entity?.FavoritePlayerIdsJson);
        var team = await dbContext.Teams
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Abbreviation == abbr, cancellationToken);

        var nhlAbbr = !string.IsNullOrWhiteSpace(entity?.FavoriteNhlTeamAbbreviation)
            ? entity.FavoriteNhlTeamAbbreviation.Trim().ToUpperInvariant()
            : preferences.DefaultNhlTeamAbbreviation;
        var nhlPlayerIds = ParsePlayerIds(entity?.FavoriteNhlPlayerIdsJson);
        var nhlTeam = await dbContext.NhlTeams
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Abbreviation == nhlAbbr, cancellationToken);

        var nickname = team?.Nickname ?? abbr;
        var fullName = team?.FullName ?? abbr;
        var nhlNickname = nhlTeam?.Nickname ?? nhlAbbr;
        var nhlFullName = nhlTeam?.FullName ?? nhlAbbr;
        var use24Hour = entity?.Use24HourClock ?? preferences.Use24HourClock;
        var timeZoneId = !string.IsNullOrWhiteSpace(entity?.TimeZoneId)
            ? entity.TimeZoneId.Trim()
            : preferences.TimeZoneId;
        var slateLayout = TonightSlateLayoutExtensions.ParseOrDefault(
            entity?.TonightSlateLayout, preferences.TonightSlateLayout);

        ApplyToPreferences(
            userId,
            favSport, abbr, nickname, fullName, playerIds,
            nhlAbbr, nhlNickname, nhlFullName, nhlPlayerIds,
            use24Hour, timeZoneId, slateLayout);

        return Result.Success(new UserSettingsDto(
            FavoriteSport: favSport,
            FavoriteTeamAbbreviation: abbr,
            FavoriteTeamNickname: nickname,
            FavoriteTeamFullName: fullName,
            FavoritePlayerIds: playerIds,
            FavoriteNhlTeamAbbreviation: nhlAbbr,
            FavoriteNhlTeamNickname: nhlNickname,
            FavoriteNhlTeamFullName: nhlFullName,
            FavoriteNhlPlayerIds: nhlPlayerIds,
            Use24HourClock: use24Hour,
            TimeZoneId: timeZoneId,
            UpdatedUtc: entity?.UpdatedUtc ?? DateTime.UtcNow,
            TonightSlateLayout: slateLayout));
    }

    public async Task<Result<UserSettingsDto>> SaveSettingsAsync(
        int? userId,
        string favoriteTeamAbbreviation,
        IReadOnlyCollection<int> favoritePlayerIds,
        bool? use24HourClock = null,
        string? timeZoneId = null,
        SportKind? favoriteSport = null,
        string? favoriteNhlTeamAbbreviation = null,
        IReadOnlyCollection<int>? favoriteNhlPlayerIds = null,
        TonightSlateLayout? tonightSlateLayout = null,
        CancellationToken cancellationToken = default)
    {
        if (userId is not > 0)
        {
            return Result.Failure<UserSettingsDto>(
                Error.Unauthorized("Settings.AuthRequired", "Please sign in to save your favorites and preferences."));
        }

        if (string.IsNullOrWhiteSpace(favoriteTeamAbbreviation))
        {
            return Result.Failure<UserSettingsDto>(
                Error.BadRequest("Settings.InvalidTeam", "A favorite team abbreviation is required."));
        }

        var entity = await dbContext.UserSettings
            .FirstOrDefaultAsync(x => x.UserId == userId.Value, cancellationToken);

        var resolvedSport = favoriteSport
            ?? SportKindExtensions.ParseOrDefault(entity?.FavoriteSport, preferences.FavoriteSport);

        var abbr = favoriteTeamAbbreviation.Trim().ToUpperInvariant();
        var team = await dbContext.Teams
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Abbreviation == abbr, cancellationToken);

        var nhlAbbr = !string.IsNullOrWhiteSpace(favoriteNhlTeamAbbreviation)
            ? favoriteNhlTeamAbbreviation.Trim().ToUpperInvariant()
            : (!string.IsNullOrWhiteSpace(entity?.FavoriteNhlTeamAbbreviation)
                ? entity.FavoriteNhlTeamAbbreviation.Trim().ToUpperInvariant()
                : preferences.DefaultNhlTeamAbbreviation);

        var nhlTeam = await dbContext.NhlTeams
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Abbreviation == nhlAbbr, cancellationToken);

        var normalizedIds = favoritePlayerIds
            .Where(id => id > 0)
            .Distinct()
            .OrderBy(id => id)
            .ToList();

        var normalizedNhlIds = favoriteNhlPlayerIds is not null
            ? favoriteNhlPlayerIds.Where(id => id > 0).Distinct().OrderBy(id => id).ToList()
            : ParsePlayerIds(entity?.FavoriteNhlPlayerIdsJson);

        var idsJson = JsonSerializer.Serialize(normalizedIds);
        var nhlIdsJson = JsonSerializer.Serialize(normalizedNhlIds);
        var now = DateTime.UtcNow;

        var resolved24Hour = use24HourClock ?? entity?.Use24HourClock ?? preferences.Use24HourClock;
        var resolvedTz = !string.IsNullOrWhiteSpace(timeZoneId)
            ? timeZoneId.Trim()
            : (!string.IsNullOrWhiteSpace(entity?.TimeZoneId) ? entity.TimeZoneId : preferences.TimeZoneId);
        var resolvedLayout = tonightSlateLayout
            ?? TonightSlateLayoutExtensions.ParseOrDefault(entity?.TonightSlateLayout, preferences.TonightSlateLayout);

        if (entity is null)
        {
            entity = new UserSettingsEntity
            {
                UserId = userId.Value,
                FavoriteSport = resolvedSport.ToCode(),
                FavoriteTeamAbbreviation = abbr,
                FavoritePlayerIdsJson = idsJson,
                FavoriteNhlTeamAbbreviation = nhlAbbr,
                FavoriteNhlPlayerIdsJson = nhlIdsJson,
                Use24HourClock = resolved24Hour,
                TimeZoneId = resolvedTz,
                TonightSlateLayout = resolvedLayout.ToStorageString(),
                UpdatedUtc = now
            };
            dbContext.UserSettings.Add(entity);
        }
        else
        {
            entity.FavoriteSport = resolvedSport.ToCode();
            entity.FavoriteTeamAbbreviation = abbr;
            entity.FavoritePlayerIdsJson = idsJson;
            entity.FavoriteNhlTeamAbbreviation = nhlAbbr;
            entity.FavoriteNhlPlayerIdsJson = nhlIdsJson;
            entity.Use24HourClock = resolved24Hour;
            entity.TimeZoneId = resolvedTz;
            entity.TonightSlateLayout = resolvedLayout.ToStorageString();
            entity.UpdatedUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var nickname = team?.Nickname ?? abbr;
        var fullName = team?.FullName ?? abbr;
        var nhlNickname = nhlTeam?.Nickname ?? nhlAbbr;
        var nhlFullName = nhlTeam?.FullName ?? nhlAbbr;

        ApplyToPreferences(
            userId.Value,
            resolvedSport, abbr, nickname, fullName, normalizedIds,
            nhlAbbr, nhlNickname, nhlFullName, normalizedNhlIds,
            resolved24Hour, resolvedTz, resolvedLayout);

        return Result.Success(new UserSettingsDto(
            FavoriteSport: resolvedSport,
            FavoriteTeamAbbreviation: abbr,
            FavoriteTeamNickname: nickname,
            FavoriteTeamFullName: fullName,
            FavoritePlayerIds: normalizedIds,
            FavoriteNhlTeamAbbreviation: nhlAbbr,
            FavoriteNhlTeamNickname: nhlNickname,
            FavoriteNhlTeamFullName: nhlFullName,
            FavoriteNhlPlayerIds: normalizedNhlIds,
            Use24HourClock: resolved24Hour,
            TimeZoneId: resolvedTz,
            UpdatedUtc: now,
            TonightSlateLayout: resolvedLayout));
    }

    public async Task<Result> SaveActiveSportAsync(
        int userId,
        SportKind sport,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return Result.Failure(Error.Unauthorized("Settings.AuthRequired", "Sign in required."));

        var now = DateTime.UtcNow;
        var entity = await dbContext.UserSettings
            .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        if (entity is null)
        {
            dbContext.UserSettings.Add(new UserSettingsEntity
            {
                UserId = userId,
                FavoriteSport = sport.ToCode(),
                FavoriteTeamAbbreviation = preferences.DefaultTeamAbbreviation,
                FavoritePlayerIdsJson = JsonSerializer.Serialize(preferences.FavoritePlayerIds.OrderBy(id => id)),
                FavoriteNhlTeamAbbreviation = preferences.DefaultNhlTeamAbbreviation,
                FavoriteNhlPlayerIdsJson = JsonSerializer.Serialize(preferences.FavoriteNhlPlayerIds.OrderBy(id => id)),
                Use24HourClock = preferences.Use24HourClock,
                TimeZoneId = preferences.TimeZoneId,
                TonightSlateLayout = preferences.TonightSlateLayout.ToStorageString(),
                UpdatedUtc = now
            });
        }
        else
        {
            entity.FavoriteSport = sport.ToCode();
            entity.UpdatedUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        preferences.FavoriteSport = sport;
        preferences.NotifyChanged();
        return Result.Success();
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

    public async Task<Result<IReadOnlyList<SettingsTeamOption>>> GetNhlTeamOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var teams = await dbContext.NhlTeams
            .AsNoTracking()
            .OrderBy(t => t.FullName)
            .Select(t => new SettingsTeamOption(0, t.Abbreviation, t.FullName, t.Nickname))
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

    public async Task<Result<IReadOnlyList<SettingsPlayerOption>>> GetNhlPlayerOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var latestSeason = await dbContext.NhlSkaterSeasonStats
            .AsNoTracking()
            .OrderByDescending(x => x.Season)
            .Select(x => x.Season)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(latestSeason))
        {
            var skaters = await dbContext.NhlSkaterSeasonStats
                .AsNoTracking()
                .Where(x => x.Season == latestSeason)
                .OrderByDescending(x => x.Points)
                .ThenBy(x => x.PlayerName)
                .Select(x => new SettingsPlayerOption(x.PlayerId, x.PlayerName, x.TeamAbbreviation))
                .ToListAsync(cancellationToken);

            var goalies = await dbContext.NhlGoalieSeasonStats
                .AsNoTracking()
                .Where(x => x.Season == latestSeason)
                .OrderByDescending(x => x.Wins)
                .ThenBy(x => x.PlayerName)
                .Select(x => new SettingsPlayerOption(x.PlayerId, x.PlayerName, x.TeamAbbreviation))
                .ToListAsync(cancellationToken);

            var combined = skaters.Concat(goalies)
                .GroupBy(x => x.PlayerId)
                .Select(g => g.First())
                .ToList();

            return Result.Success<IReadOnlyList<SettingsPlayerOption>>(combined);
        }

        var fromPlayers = await dbContext.NhlPlayers
            .AsNoTracking()
            .OrderBy(p => p.FullName)
            .Select(p => new SettingsPlayerOption(p.PlayerId, p.FullName, p.TeamAbbreviation))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SettingsPlayerOption>>(fromPlayers);
    }

    private void ApplyToPreferences(
        int? userId,
        SportKind favoriteSport,
        string abbr,
        string nickname,
        string fullName,
        IReadOnlyList<int> playerIds,
        string nhlAbbr,
        string nhlNickname,
        string nhlFullName,
        IReadOnlyList<int> nhlPlayerIds,
        bool use24HourClock,
        string timeZoneId,
        TonightSlateLayout slateLayout)
    {
        preferences.UserId = userId;
        preferences.IsLoaded = true;
        preferences.FavoriteSport = favoriteSport;
        preferences.DefaultTeamAbbreviation = abbr;
        preferences.FavoriteTeamNickname = nickname;
        preferences.FavoriteTeamFullName = fullName;
        preferences.FavoritePlayerIds = new HashSet<int>(playerIds);
        preferences.DefaultNhlTeamAbbreviation = nhlAbbr;
        preferences.FavoriteNhlTeamNickname = nhlNickname;
        preferences.FavoriteNhlTeamFullName = nhlFullName;
        preferences.FavoriteNhlPlayerIds = new HashSet<int>(nhlPlayerIds);
        preferences.Use24HourClock = use24HourClock;
        preferences.TimeZoneId = timeZoneId;
        preferences.TonightSlateLayout = slateLayout;
        preferences.NotifyChanged();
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
