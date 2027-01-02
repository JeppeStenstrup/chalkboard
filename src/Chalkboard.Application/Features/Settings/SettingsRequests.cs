using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Data.Features;
using Chalkboard.Data.Settings;
using Mediator;

namespace Chalkboard.Application.Features.Settings;

public sealed record SettingsOptionsVm(
    IReadOnlyList<SettingsTeamOption> Teams,
    IReadOnlyList<SettingsPlayerOption> Players,
    IReadOnlyList<SettingsTeamOption> NhlTeams,
    IReadOnlyList<SettingsPlayerOption> NhlPlayers);

public sealed record SettingsPageVm(
    SettingsOptionsVm Options,
    UserSettingsDto? Settings);

public sealed record GetSettingsPageQuery(int? UserId, bool IncludeNhl, GuestPreferencesDto? GuestPreferences = null) : IQuery<Result<SettingsPageVm>>;

public sealed class GetSettingsPageQueryHandler(UserSettingsService settingsService)
    : IQueryHandler<GetSettingsPageQuery, Result<SettingsPageVm>>
{
    public async ValueTask<Result<SettingsPageVm>> Handle(
        GetSettingsPageQuery query,
        CancellationToken cancellationToken)
    {
        var teamsTask = settingsService.GetTeamOptionsAsync(cancellationToken);
        var playersTask = settingsService.GetPlayerOptionsAsync(cancellationToken);
        var nhlTeamsTask = query.IncludeNhl
            ? settingsService.GetNhlTeamOptionsAsync(cancellationToken)
            : Task.FromResult(Result.Success<IReadOnlyList<SettingsTeamOption>>([]));
        var nhlPlayersTask = query.IncludeNhl
            ? settingsService.GetNhlPlayerOptionsAsync(cancellationToken)
            : Task.FromResult(Result.Success<IReadOnlyList<SettingsPlayerOption>>([]));
        var settingsTask = settingsService.GetSettingsAsync(query.UserId, query.GuestPreferences, cancellationToken);

        await Task.WhenAll(teamsTask, playersTask, nhlTeamsTask, nhlPlayersTask, settingsTask);

        var teams = (await teamsTask).TryGetValue(out var t) ? t : [];
        var players = (await playersTask).TryGetValue(out var p) ? p : [];
        var nhlTeams = (await nhlTeamsTask).TryGetValue(out var nt) ? nt : [];
        var nhlPlayers = (await nhlPlayersTask).TryGetValue(out var np) ? np : [];
        var settings = (await settingsTask).TryGetValue(out var s) ? s : null;

        return Result.Success(new SettingsPageVm(new SettingsOptionsVm(teams, players, nhlTeams, nhlPlayers), settings));
    }
}

public sealed record GetSettingsOptionsQuery(bool IncludeNhl) : IQuery<Result<SettingsOptionsVm>>;

public sealed class GetSettingsOptionsQueryHandler(UserSettingsService settingsService)
    : IQueryHandler<GetSettingsOptionsQuery, Result<SettingsOptionsVm>>
{
    public async ValueTask<Result<SettingsOptionsVm>> Handle(
        GetSettingsOptionsQuery query,
        CancellationToken cancellationToken)
    {
        var teamsTask = settingsService.GetTeamOptionsAsync(cancellationToken);
        var playersTask = settingsService.GetPlayerOptionsAsync(cancellationToken);
        var nhlTeamsTask = query.IncludeNhl
            ? settingsService.GetNhlTeamOptionsAsync(cancellationToken)
            : Task.FromResult(Result.Success<IReadOnlyList<SettingsTeamOption>>([]));
        var nhlPlayersTask = query.IncludeNhl
            ? settingsService.GetNhlPlayerOptionsAsync(cancellationToken)
            : Task.FromResult(Result.Success<IReadOnlyList<SettingsPlayerOption>>([]));

        await Task.WhenAll(teamsTask, playersTask, nhlTeamsTask, nhlPlayersTask);

        var teams = (await teamsTask).TryGetValue(out var t) ? t : [];
        var players = (await playersTask).TryGetValue(out var p) ? p : [];
        var nhlTeams = (await nhlTeamsTask).TryGetValue(out var nt) ? nt : [];
        var nhlPlayers = (await nhlPlayersTask).TryGetValue(out var np) ? np : [];

        return Result.Success(new SettingsOptionsVm(teams, players, nhlTeams, nhlPlayers));
    }
}

public sealed record SaveUserSettingsCommand(
    int? UserId,
    string? FavoriteTeamAbbreviation,
    IReadOnlyCollection<int> FavoritePlayerIds,
    bool Use24HourClock,
    string TimeZoneId,
    SportKind FavoriteSport,
    string? FavoriteNhlTeamAbbreviation,
    IReadOnlyCollection<int>? FavoriteNhlPlayerIds,
    TonightSlateLayout TonightSlateLayout,
    ThemeMode Theme,
    DateFormatPreference DateFormat = DateFormatPreference.Ymd) : ICommand<Result<UserSettingsDto>>;

public sealed class SaveUserSettingsCommandHandler(UserSettingsService settingsService)
    : ICommandHandler<SaveUserSettingsCommand, Result<UserSettingsDto>>
{
    public async ValueTask<Result<UserSettingsDto>> Handle(
        SaveUserSettingsCommand command,
        CancellationToken cancellationToken) =>
        await settingsService.SaveSettingsAsync(
            command.UserId,
            command.FavoriteTeamAbbreviation,
            command.FavoritePlayerIds,
            use24HourClock: command.Use24HourClock,
            timeZoneId: command.TimeZoneId,
            favoriteSport: command.FavoriteSport,
            favoriteNhlTeamAbbreviation: command.FavoriteNhlTeamAbbreviation,
            favoriteNhlPlayerIds: command.FavoriteNhlPlayerIds,
            tonightSlateLayout: command.TonightSlateLayout,
            theme: command.Theme,
            dateFormat: command.DateFormat,
            cancellationToken: cancellationToken);
}

public sealed record SaveUserThemeCommand(int UserId, ThemeMode Theme) : ICommand<Result>;

public sealed class SaveUserThemeCommandHandler(UserSettingsService settingsService)
    : ICommandHandler<SaveUserThemeCommand, Result>
{
    public async ValueTask<Result> Handle(
        SaveUserThemeCommand command,
        CancellationToken cancellationToken) =>
        await settingsService.SaveThemeAsync(command.UserId, command.Theme, cancellationToken);
}

public sealed record SaveUserClockFormatCommand(int UserId, bool Use24HourClock) : ICommand<Result>;

public sealed class SaveUserClockFormatCommandHandler(UserSettingsService settingsService)
    : ICommandHandler<SaveUserClockFormatCommand, Result>
{
    public async ValueTask<Result> Handle(
        SaveUserClockFormatCommand command,
        CancellationToken cancellationToken) =>
        await settingsService.SaveClockFormatAsync(command.UserId, command.Use24HourClock, cancellationToken);
}

public sealed record SaveActiveSportCommand(int UserId, SportKind Sport) : ICommand<Result>;

public sealed class SaveActiveSportCommandHandler(UserSettingsService settingsService)
    : ICommandHandler<SaveActiveSportCommand, Result>
{
    public async ValueTask<Result> Handle(
        SaveActiveSportCommand command,
        CancellationToken cancellationToken) =>
        await settingsService.SaveActiveSportAsync(command.UserId, command.Sport, cancellationToken);
}

public sealed record LayoutSessionVm(SportKind FavoriteSport, ThemeMode Theme);

public sealed record InitializeLayoutSessionCommand(int? UserId, GuestPreferencesDto? GuestPreferences = null) : ICommand<Result<LayoutSessionVm>>;

public sealed class InitializeLayoutSessionCommandHandler(
    FeatureFlagCache featureFlags,
    FeatureFlagService featureFlagService,
    UserSettingsService settingsService) : ICommandHandler<InitializeLayoutSessionCommand, Result<LayoutSessionVm>>
{
    public async ValueTask<Result<LayoutSessionVm>> Handle(
        InitializeLayoutSessionCommand command,
        CancellationToken cancellationToken)
    {
        if (!featureFlags.IsInitialized)
        {
            await featureFlagService.EnsureSeededAndWarmCacheAsync(cancellationToken);
        }

        var settingsRes = await settingsService.GetSettingsAsync(command.UserId, command.GuestPreferences, cancellationToken);
        var favSport = settingsRes.TryGetValue(out var settings) ? settings.FavoriteSport : SportKind.Nba;
        var preferredTheme = settingsRes.TryGetValue(out var themeSettings) ? themeSettings.Theme : ThemeMode.Dark;

        return Result.Success(new LayoutSessionVm(favSport, preferredTheme));
    }
}
