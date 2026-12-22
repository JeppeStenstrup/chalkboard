namespace Chalkboard.Core.Nba;

public sealed record DailySlateConcludedItemDto(
    string GameId,
    string GameDate,
    string AwayTeam,
    string HomeTeam,
    int AwayScore,
    int HomeScore,
    bool HasPbp,
    int ClutchEvents,
    bool InvolvesFocusTeam);

public sealed record DailySlateUpcomingItemDto(
    string GameId,
    string GameDate,
    string? GameTimeUtc,
    string StatusText,
    string AwayTeam,
    string HomeTeam,
    string? Broadcaster,
    string? TopMismatchBadge,
    bool InvolvesFocusTeam);
