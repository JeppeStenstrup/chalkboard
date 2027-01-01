namespace Chalkboard.Core.Admin;

public sealed record LaunchReadinessCheckDto(
    string Key,
    string Label,
    bool Passed,
    string Detail,
    string Category);

public sealed record LaunchReadinessDto(
    int PassedCount,
    int TotalCount,
    bool ReadyForV1,
    IReadOnlyList<LaunchReadinessCheckDto> Checks);
