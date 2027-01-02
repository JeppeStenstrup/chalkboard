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
    string Nickname,
    string? LogoUrl = null,
    string? LogoDarkUrl = null);

public sealed record SettingsPlayerOption(
    int PlayerId,
    string PlayerName,
    string TeamAbbreviation);

public sealed record UserSettingsDto(
    SportKind FavoriteSport,
    string? FavoriteTeamAbbreviation,
    string? FavoriteTeamNickname,
    string? FavoriteTeamFullName,
    IReadOnlyList<int> FavoritePlayerIds,
    string? FavoriteNhlTeamAbbreviation,
    string? FavoriteNhlTeamNickname,
    string? FavoriteNhlTeamFullName,
    IReadOnlyList<int> FavoriteNhlPlayerIds,
    bool Use24HourClock,
    string TimeZoneId,
    DateTime UpdatedUtc,
    TonightSlateLayout TonightSlateLayout = TonightSlateLayout.FavoriteSpotlight,
    ThemeMode Theme = ThemeMode.Dark,
    DateFormatPreference DateFormat = DateFormatPreference.Ymd);

public sealed class UserSettingsService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    ChalkboardPreferences preferences)
{
    public async Task<Result<UserSettingsDto>> GetSettingsAsync(
        int? userId = null,
        CancellationToken cancellationToken = default) =>
        await GetSettingsAsync(userId, guestPreferences: null, cancellationToken);

    public async Task<Result<UserSettingsDto>> GetSettingsAsync(
        int? userId,
        GuestPreferencesDto? guestPreferences,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        UserSettingsEntity? entity = null;
        if (userId is > 0)
        {
            entity = await dbContext.UserSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.UserId == userId.Value, cancellationToken);
        }

        var useGuest = entity is null && userId is not > 0 && guestPreferences is not null;

        var favSport = useGuest
            ? guestPreferences!.FavoriteSport
            : SportKindExtensions.ParseOrDefault(entity?.FavoriteSport, preferences.FavoriteSport);

        string? abbr = useGuest
            ? guestPreferences!.FavoriteTeamAbbreviation
            : (!string.IsNullOrWhiteSpace(entity?.FavoriteTeamAbbreviation)
                ? entity.FavoriteTeamAbbreviation.Trim().ToUpperInvariant()
                : (userId is not > 0 ? preferences.DefaultTeamAbbreviation : null));

        var playerIds = useGuest
            ? (guestPreferences!.FavoritePlayerIds?.ToList() ?? [])
            : (entity is not null
                ? ParsePlayerIds(entity.FavoritePlayerIdsJson)
                : (userId is not > 0 ? preferences.FavoritePlayerIds.ToList() : []));

        var team = abbr is not null
            ? await dbContext.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Abbreviation == abbr, cancellationToken)
            : null;

        string? nhlAbbr = useGuest
            ? guestPreferences!.FavoriteNhlTeamAbbreviation
            : (!string.IsNullOrWhiteSpace(entity?.FavoriteNhlTeamAbbreviation)
                ? entity.FavoriteNhlTeamAbbreviation.Trim().ToUpperInvariant()
                : (userId is not > 0 ? preferences.DefaultNhlTeamAbbreviation : null));

        var nhlPlayerIds = useGuest
            ? (guestPreferences!.FavoriteNhlPlayerIds?.ToList() ?? [])
            : (entity is not null
                ? ParsePlayerIds(entity.FavoriteNhlPlayerIdsJson)
                : (userId is not > 0 ? preferences.FavoriteNhlPlayerIds.ToList() : []));

        var nhlTeam = nhlAbbr is not null
            ? await dbContext.NhlTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Abbreviation == nhlAbbr, cancellationToken)
            : null;

        var nickname = abbr is not null ? (team?.Nickname ?? abbr) : null;
        var fullName = abbr is not null ? (team?.FullName ?? abbr) : null;
        var nhlNickname = nhlAbbr is not null ? (nhlTeam?.Nickname ?? nhlAbbr) : null;
        var nhlFullName = nhlAbbr is not null ? (nhlTeam?.FullName ?? nhlAbbr) : null;
        var use24Hour = useGuest
            ? guestPreferences!.Use24HourClock
            : (entity?.Use24HourClock ?? preferences.Use24HourClock);
        var timeZoneId = useGuest
            ? (!string.IsNullOrWhiteSpace(guestPreferences!.TimeZoneId) ? guestPreferences.TimeZoneId.Trim() : preferences.TimeZoneId)
            : (!string.IsNullOrWhiteSpace(entity?.TimeZoneId) ? entity.TimeZoneId.Trim() : preferences.TimeZoneId);
        var dateFormat = useGuest
            ? guestPreferences!.DateFormat
            : DateFormatPreferenceExtensions.ParseOrDefault(entity?.DateFormat, preferences.DateFormat);
        var slateLayout = useGuest
            ? guestPreferences!.TonightSlateLayout
            : TonightSlateLayoutExtensions.ParseOrDefault(entity?.TonightSlateLayout, preferences.TonightSlateLayout);
        var theme = useGuest
            ? guestPreferences!.Theme
            : ThemeModeExtensions.ParseOrDefault(entity?.Theme, preferences.Theme);

        ApplyToPreferences(
            userId,
            favSport, abbr, nickname, fullName, playerIds,
            nhlAbbr, nhlNickname, nhlFullName, nhlPlayerIds,
            use24Hour, timeZoneId, dateFormat, slateLayout, theme);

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
            TonightSlateLayout: slateLayout,
            Theme: theme,
            DateFormat: dateFormat));
    }

    public async Task<Result<UserSettingsDto>> SaveSettingsAsync(
        int? userId,
        string? favoriteTeamAbbreviation,
        IReadOnlyCollection<int> favoritePlayerIds,
        bool? use24HourClock = null,
        string? timeZoneId = null,
        SportKind? favoriteSport = null,
        string? favoriteNhlTeamAbbreviation = null,
        IReadOnlyCollection<int>? favoriteNhlPlayerIds = null,
        TonightSlateLayout? tonightSlateLayout = null,
        ThemeMode? theme = null,
        DateFormatPreference? dateFormat = null,
        CancellationToken cancellationToken = default)
    {
        if (userId is not > 0)
        {
            return Result.Failure<UserSettingsDto>(
                Error.Unauthorized("Settings.AuthRequired", "Please sign in to save your favorites and preferences."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.UserSettings
            .FirstOrDefaultAsync(x => x.UserId == userId.Value, cancellationToken);

        var resolvedSport = favoriteSport
            ?? SportKindExtensions.ParseOrDefault(entity?.FavoriteSport, preferences.FavoriteSport);

        string? abbr = string.IsNullOrWhiteSpace(favoriteTeamAbbreviation)
            ? null
            : favoriteTeamAbbreviation.Trim().ToUpperInvariant();
        var team = abbr is not null
            ? await dbContext.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Abbreviation == abbr, cancellationToken)
            : null;

        string? nhlAbbr = favoriteNhlTeamAbbreviation is not null
            ? (string.IsNullOrWhiteSpace(favoriteNhlTeamAbbreviation) ? null : favoriteNhlTeamAbbreviation.Trim().ToUpperInvariant())
            : (!string.IsNullOrWhiteSpace(entity?.FavoriteNhlTeamAbbreviation)
                ? entity.FavoriteNhlTeamAbbreviation.Trim().ToUpperInvariant()
                : null);

        var nhlTeam = nhlAbbr is not null
            ? await dbContext.NhlTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Abbreviation == nhlAbbr, cancellationToken)
            : null;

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
        var resolvedDateFormat = dateFormat
            ?? DateFormatPreferenceExtensions.ParseOrDefault(entity?.DateFormat, preferences.DateFormat);
        var resolvedLayout = tonightSlateLayout
            ?? TonightSlateLayoutExtensions.ParseOrDefault(entity?.TonightSlateLayout, preferences.TonightSlateLayout);
        var resolvedTheme = theme
            ?? ThemeModeExtensions.ParseOrDefault(entity?.Theme, preferences.Theme);

        if (entity is null)
        {
            entity = new UserSettingsEntity
            {
                UserId = userId.Value,
                FavoriteSport = resolvedSport.ToCode(),
                FavoriteTeamAbbreviation = abbr ?? string.Empty,
                FavoritePlayerIdsJson = idsJson,
                FavoriteNhlTeamAbbreviation = nhlAbbr ?? string.Empty,
                FavoriteNhlPlayerIdsJson = nhlIdsJson,
                Use24HourClock = resolved24Hour,
                TimeZoneId = resolvedTz,
                DateFormat = resolvedDateFormat.ToCode(),
                TonightSlateLayout = resolvedLayout.ToStorageString(),
                Theme = resolvedTheme.ToCode(),
                UpdatedUtc = now
            };
            dbContext.UserSettings.Add(entity);
        }
        else
        {
            entity.FavoriteSport = resolvedSport.ToCode();
            entity.FavoriteTeamAbbreviation = abbr ?? string.Empty;
            entity.FavoritePlayerIdsJson = idsJson;
            entity.FavoriteNhlTeamAbbreviation = nhlAbbr ?? string.Empty;
            entity.FavoriteNhlPlayerIdsJson = nhlIdsJson;
            entity.Use24HourClock = resolved24Hour;
            entity.TimeZoneId = resolvedTz;
            entity.DateFormat = resolvedDateFormat.ToCode();
            entity.TonightSlateLayout = resolvedLayout.ToStorageString();
            entity.Theme = resolvedTheme.ToCode();
            entity.UpdatedUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var nickname = abbr is not null ? (team?.Nickname ?? abbr) : null;
        var fullName = abbr is not null ? (team?.FullName ?? abbr) : null;
        var nhlNickname = nhlAbbr is not null ? (nhlTeam?.Nickname ?? nhlAbbr) : null;
        var nhlFullName = nhlAbbr is not null ? (nhlTeam?.FullName ?? nhlAbbr) : null;

        ApplyToPreferences(
            userId.Value,
            resolvedSport, abbr, nickname, fullName, normalizedIds,
            nhlAbbr, nhlNickname, nhlFullName, normalizedNhlIds,
            resolved24Hour, resolvedTz, resolvedDateFormat, resolvedLayout, resolvedTheme);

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
            TonightSlateLayout: resolvedLayout,
            Theme: resolvedTheme,
            DateFormat: resolvedDateFormat));
    }

    public async Task<Result> SaveActiveSportAsync(
        int userId,
        SportKind sport,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return Result.Failure(Error.Unauthorized("Settings.AuthRequired", "Sign in required."));

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var entity = await dbContext.UserSettings
            .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        if (entity is null)
        {
            dbContext.UserSettings.Add(new UserSettingsEntity
            {
                UserId = userId,
                FavoriteSport = sport.ToCode(),
                FavoriteTeamAbbreviation = preferences.DefaultTeamAbbreviation ?? string.Empty,
                FavoritePlayerIdsJson = JsonSerializer.Serialize(preferences.FavoritePlayerIds.OrderBy(id => id)),
                FavoriteNhlTeamAbbreviation = preferences.DefaultNhlTeamAbbreviation ?? string.Empty,
                FavoriteNhlPlayerIdsJson = JsonSerializer.Serialize(preferences.FavoriteNhlPlayerIds.OrderBy(id => id)),
                Use24HourClock = preferences.Use24HourClock,
                TimeZoneId = preferences.TimeZoneId,
                DateFormat = preferences.DateFormat.ToCode(),
                TonightSlateLayout = preferences.TonightSlateLayout.ToStorageString(),
                Theme = preferences.Theme.ToCode(),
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

    public async Task<Result> SaveThemeAsync(
        int userId,
        ThemeMode theme,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return Result.Failure(Error.Unauthorized("Settings.AuthRequired", "Sign in required."));

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var entity = await dbContext.UserSettings
            .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        if (entity is null)
        {
            dbContext.UserSettings.Add(new UserSettingsEntity
            {
                UserId = userId,
                FavoriteSport = preferences.FavoriteSport.ToCode(),
                FavoriteTeamAbbreviation = preferences.DefaultTeamAbbreviation ?? string.Empty,
                FavoritePlayerIdsJson = JsonSerializer.Serialize(preferences.FavoritePlayerIds.OrderBy(id => id)),
                FavoriteNhlTeamAbbreviation = preferences.DefaultNhlTeamAbbreviation ?? string.Empty,
                FavoriteNhlPlayerIdsJson = JsonSerializer.Serialize(preferences.FavoriteNhlPlayerIds.OrderBy(id => id)),
                Use24HourClock = preferences.Use24HourClock,
                TimeZoneId = preferences.TimeZoneId,
                DateFormat = preferences.DateFormat.ToCode(),
                TonightSlateLayout = preferences.TonightSlateLayout.ToStorageString(),
                Theme = theme.ToCode(),
                UpdatedUtc = now
            });
        }
        else
        {
            entity.Theme = theme.ToCode();
            entity.UpdatedUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        preferences.Theme = theme;
        preferences.NotifyChanged();
        return Result.Success();
    }

    public async Task<Result> SaveClockFormatAsync(
        int userId,
        bool use24HourClock,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return Result.Failure(Error.Unauthorized("Settings.AuthRequired", "Sign in required."));

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var entity = await dbContext.UserSettings
            .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        if (entity is null)
        {
            dbContext.UserSettings.Add(new UserSettingsEntity
            {
                UserId = userId,
                FavoriteSport = preferences.FavoriteSport.ToCode(),
                FavoriteTeamAbbreviation = preferences.DefaultTeamAbbreviation ?? string.Empty,
                FavoritePlayerIdsJson = JsonSerializer.Serialize(preferences.FavoritePlayerIds.OrderBy(id => id)),
                FavoriteNhlTeamAbbreviation = preferences.DefaultNhlTeamAbbreviation ?? string.Empty,
                FavoriteNhlPlayerIdsJson = JsonSerializer.Serialize(preferences.FavoriteNhlPlayerIds.OrderBy(id => id)),
                Use24HourClock = use24HourClock,
                TimeZoneId = preferences.TimeZoneId,
                DateFormat = preferences.DateFormat.ToCode(),
                TonightSlateLayout = preferences.TonightSlateLayout.ToStorageString(),
                Theme = preferences.Theme.ToCode(),
                UpdatedUtc = now
            });
        }
        else
        {
            entity.Use24HourClock = use24HourClock;
            entity.UpdatedUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        preferences.Use24HourClock = use24HourClock;
        preferences.NotifyChanged();
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<SettingsTeamOption>>> GetTeamOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var rows = await dbContext.Teams
            .AsNoTracking()
            .OrderBy(t => t.FullName)
            .Select(t => new { t.TeamId, t.Abbreviation, t.FullName, t.Nickname, t.LogoUrl })
            .ToListAsync(cancellationToken);

        var teams = rows
            .Select(t => new SettingsTeamOption(
                t.TeamId,
                t.Abbreviation,
                t.FullName,
                t.Nickname,
                TeamLogoUrls.ForNba(t.TeamId, t.Abbreviation, t.LogoUrl)))
            .ToList();

        return Result.Success<IReadOnlyList<SettingsTeamOption>>(teams);
    }

    public async Task<Result<IReadOnlyList<SettingsTeamOption>>> GetNhlTeamOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var rows = await dbContext.NhlTeams
            .AsNoTracking()
            .OrderBy(t => t.FullName)
            .Select(t => new { t.Abbreviation, t.FullName, t.Nickname, t.LogoUrl, t.LogoDarkUrl })
            .ToListAsync(cancellationToken);

        var teams = rows
            .Select(t => new SettingsTeamOption(
                0,
                t.Abbreviation,
                t.FullName,
                t.Nickname,
                TeamLogoUrls.ForNhl(t.Abbreviation, false, t.LogoUrl, t.LogoDarkUrl),
                TeamLogoUrls.ForNhl(t.Abbreviation, true, t.LogoUrl, t.LogoDarkUrl)))
            .ToList();

        return Result.Success<IReadOnlyList<SettingsTeamOption>>(teams);
    }

    public async Task<Result<IReadOnlyList<SettingsPlayerOption>>> GetPlayerOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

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
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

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
        string? abbr,
        string? nickname,
        string? fullName,
        IReadOnlyList<int> playerIds,
        string? nhlAbbr,
        string? nhlNickname,
        string? nhlFullName,
        IReadOnlyList<int> nhlPlayerIds,
        bool use24HourClock,
        string timeZoneId,
        DateFormatPreference dateFormat,
        TonightSlateLayout slateLayout,
        ThemeMode theme)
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
        preferences.DateFormat = dateFormat;
        preferences.TonightSlateLayout = slateLayout;
        preferences.Theme = theme;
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
