namespace Chalkboard.Core.Nba;

public sealed record TeamPulseWindowDto(
    string Label,
    int GamesPlayed,
    int Wins,
    int Losses,
    double WinPct,
    double PtsPerGame,
    double? OppPtsPerGame,
    double PointDiff,
    double FgPct,
    double Fg3Pct,
    double TsPct,
    double RebPerGame,
    double AstPerGame,
    double TovPerGame);

public sealed record LastGamePerformerDto(
    int PlayerId,
    string PlayerName,
    double Minutes,
    int Pts,
    int Reb,
    int Ast,
    int Stl,
    int Blk,
    int Fgm,
    int Fga,
    int Fg3m,
    int Fg3a,
    int PlusMinus);

public sealed record HotHandPlayerDto(
    int PlayerId,
    string PlayerName,
    int GamesPlayed,
    double PtsPerGame,
    double RebPerGame,
    double AstPerGame,
    double TsPct,
    double PlusMinusPerGame);

public sealed record LastGameSummaryDto(
    string GameId,
    string GameDate,
    string OpponentAbbreviation,
    bool IsHome,
    int TeamScore,
    int OpponentScore,
    bool Won,
    double FgPct,
    double Fg3Pct,
    double TsPct,
    int Reb,
    int Ast,
    int Tov,
    IReadOnlyList<LastGamePerformerDto> TopPerformers);

public sealed record InjuredPlayerDto(
    string PlayerName,
    string TeamAbbreviation,
    string? Position,
    string Status,
    string? InjuryType,
    string? ReturnDate,
    string? ShortComment,
    string? UpdatedUtc,
    double? SeasonPtsPerGame,
    double? SeasonMinutesPerGame,
    double? SeasonPie,
    double ImpactPoints);

public sealed record FavoriteTeamPulseDto(
    string Season,
    string TeamAbbreviation,
    string FullName,
    string Nickname,
    string Conference,
    int ConferenceRank,
    string CurrentStreak,
    int HomeWins,
    int HomeLosses,
    int AwayWins,
    int AwayLosses,
    TeamPulseWindowDto SeasonWindow,
    TeamPulseWindowDto Last10Window,
    LastGameSummaryDto? LastGame,
    IReadOnlyList<HotHandPlayerDto> SeasonLeaders,
    IReadOnlyList<HotHandPlayerDto> HotHandPlayers,
    IReadOnlyList<InjuredPlayerDto> ActiveInjuries);

public sealed record TeamMatchupSnapshotDto(
    string Abbreviation,
    string FullName,
    string Nickname,
    int Wins,
    int Losses,
    double WinPct,
    int Last10Wins,
    int Last10Losses,
    string SplitLabel,
    int SplitWins,
    int SplitLosses,
    double PtsPerGame,
    double? OppPtsPerGame,
    double PointDiff,
    double Last10PointDiff,
    int? RestDays,
    bool IsBackToBack,
    IReadOnlyList<InjuredPlayerDto> Injuries,
    IReadOnlyList<TeamRecentGameDto> RecentGames);

public sealed record HeadToHeadGameDto(
    string GameId,
    string GameDate,
    bool FavoriteIsHome,
    int FavoriteScore,
    int OpponentScore,
    bool FavoriteWon);

public sealed record HeadToHeadSummaryDto(
    int FavoriteWins,
    int OpponentWins,
    IReadOnlyList<HeadToHeadGameDto> Games);

public sealed record PredictionFactorDto(
    string Name,
    double FavoriteDelta,
    string Summary);

public sealed record MatchupPredictionDto(
    double FavoriteWinProbabilityPct,
    double OpponentWinProbabilityPct,
    double ProjectedFavoriteMargin,
    string ConfidenceLabel,
    string FavoredTeamAbbreviation,
    IReadOnlyList<PredictionFactorDto> Factors);

public sealed record UpcomingPrepGameDto(
    string GameId,
    string Season,
    string GameDate,
    string? GameTimeUtc,
    string StatusText,
    bool FavoriteIsHome,
    string? ArenaName,
    string? ArenaCity,
    string? Broadcaster,
    TeamMatchupSnapshotDto FavoriteTeam,
    TeamMatchupSnapshotDto OpponentTeam,
    HeadToHeadSummaryDto HeadToHead,
    MatchupPredictionDto Prediction,
    MatchupBlueprintDto? Blueprint = null);

public sealed record GamePrepOverviewDto(
    string Season,
    string? InjuriesLastUpdatedUtc,
    bool HasScheduleData,
    bool HasInjuryData,
    FavoriteTeamPulseDto? FavoritePulse,
    UpcomingPrepGameDto? NextGame,
    IReadOnlyList<UpcomingPrepGameDto> UpcomingGames);
