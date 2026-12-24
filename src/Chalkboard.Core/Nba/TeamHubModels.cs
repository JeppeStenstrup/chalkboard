namespace Chalkboard.Core.Nba;

public sealed record TeamRecentGameDto(
    string GameId,
    string GameDate,
    string TeamAbbreviation,
    string OpponentAbbreviation,
    bool IsHome,
    int TeamScore,
    int OpponentScore,
    bool Won,
    bool HasGameDetail)
{
    public int Margin => TeamScore - OpponentScore;

    /// <summary>Away @ Home matchup label.</summary>
    public string MatchupLabel => IsHome
        ? $"{OpponentAbbreviation} @ {TeamAbbreviation}"
        : $"{TeamAbbreviation} @ {OpponentAbbreviation}";

    public string SignedMargin => Margin >= 0 ? $"+{Margin}" : $"{Margin}";

    public string Tooltip =>
        $"{MatchupLabel} • {(Won ? "W" : "L")} {TeamScore}-{OpponentScore} ({SignedMargin}) • {GameDate}";
}

public sealed record TeamStatRanksDto(
    int TotalTeams,
    int PtsRank,
    int OppPtsRank,
    int PointDiffRank,
    int FgPctRank,
    int Fg3PctRank,
    int TsPctRank,
    int RebRank,
    int AstRank,
    int TovRank);

public sealed record TeamUpcomingBriefDto(
    string GameId,
    string GameDate,
    string? GameTimeUtc,
    string StatusText,
    string OpponentAbbreviation,
    string OpponentFullName,
    string OpponentRecord,
    bool IsHome,
    string? ArenaCity,
    string? Broadcaster);

public sealed record TeamHubDto(
    string Season,
    string Abbreviation,
    string FullName,
    string Nickname,
    string Conference,
    string Division,
    int ConferenceRank,
    string CurrentStreak,
    string StreakDescription,
    int HomeWins,
    int HomeLosses,
    int AwayWins,
    int AwayLosses,
    TeamPulseWindowDto SeasonWindow,
    TeamPulseWindowDto Last10Window,
    LastGameSummaryDto? LastGame,
    TeamStatRanksDto Ranks,
    IReadOnlyList<HotHandPlayerDto> SeasonLeaders,
    IReadOnlyList<HotHandPlayerDto> HotHandPlayers,
    IReadOnlyList<TeamRecentGameDto> GameHistory,
    IReadOnlyList<InjuredPlayerDto> Injuries,
    IReadOnlyList<TeamUpcomingBriefDto> UpcomingGames,
    AssistWebDto? SeasonAssistWeb = null,
    IReadOnlyList<PlayerConsistencyRowDto>? PlayerConsistency = null);
