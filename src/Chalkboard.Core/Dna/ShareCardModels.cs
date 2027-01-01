using Chalkboard.Core.Common;

namespace Chalkboard.Core.Dna;

public sealed record GameShareCardData(
    SportKind Sport,
    string GameId,
    string Season,
    string GameDate,
    string StatusText,
    bool IsCompleted,
    string AwayTeam,
    string AwayFullName,
    string AwayRecord,
    int? AwayScore,
    string HomeTeam,
    string HomeFullName,
    string HomeRecord,
    int? HomeScore,
    MatchupDnaClashDto Clash,
    PostGameAutopsyDto? Autopsy,
    SeasonModelAccuracyDto? ModelAccuracy,
    string SiteLabel);

public sealed record FunStatShareRow(
    string Rank,
    string Title,
    string Stat,
    string Detail);

public sealed record FunStatShareCardData(
    SportKind Sport,
    string Season,
    string CategoryTitle,
    string Subtitle,
    IReadOnlyList<FunStatShareRow> Rows,
    string SiteLabel);
