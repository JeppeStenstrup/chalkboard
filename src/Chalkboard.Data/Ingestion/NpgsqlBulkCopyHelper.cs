using Npgsql;
using NpgsqlTypes;

namespace Chalkboard.Data.Ingestion;

internal static class NpgsqlBulkCopyHelper
{
    public static async Task<int> CopyShotsAsync(
        NpgsqlConnection conn,
        string season,
        IReadOnlyList<ShotRecord> shots,
        CancellationToken ct)
    {
        if (shots.Count == 0)
            return 0;

        const string sql = """
            COPY "Shots" (
                "Season", "GameId", "GameEventId", "GameDate", "PlayerId", "PlayerName", "TeamId",
                "Period", "MinutesRemaining", "SecondsRemaining", "ActionType", "ShotType",
                "ShotZoneBasic", "ShotZoneArea", "ShotZoneRange", "ShotDistance", "LocX", "LocY", "Made"
            ) FROM STDIN (FORMAT BINARY)
            """;

        var seen = new HashSet<(string, int)>(shots.Count);
        var count = 0;

        await using var writer = await conn.BeginBinaryImportAsync(sql, ct);
        foreach (var s in shots)
        {
            if (!seen.Add((s.GameId, s.GameEventId)))
                continue;

            await writer.StartRowAsync(ct);
            await writer.WriteAsync(TruncateReq(season, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(s.GameId, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(s.GameEventId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(s.GameDate, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(s.PlayerId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(s.PlayerName, 120), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(s.TeamId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(s.Period, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(s.MinutesRemaining, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(s.SecondsRemaining, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(s.ActionType, 100), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(s.ShotType, 40), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(s.ShotZoneBasic, 64), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(s.ShotZoneArea, 64), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(s.ShotZoneRange, 64), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(s.ShotDistance, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(s.LocX, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(s.LocY, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(s.Made, NpgsqlDbType.Boolean, ct);
            count++;
        }

        await writer.CompleteAsync(ct);
        return count;
    }

    public static async Task<int> CopyPlayByPlayEventsAsync(
        NpgsqlConnection conn,
        string gameId,
        IReadOnlyList<PbpEventRecord> events,
        CancellationToken ct)
    {
        if (events.Count == 0)
            return 0;

        const string sql = """
            COPY "PlayByPlayEvents" (
                "GameId", "ActionNumber", "Period", "Clock", "SecondsRemaining",
                "TeamId", "TeamAbbreviation", "PlayerId", "PlayerName", "ActionType",
                "SubType", "Description", "ScoreHome", "ScoreAway", "ScoreMargin",
                "IsFieldGoal", "ShotResult", "XLegacy", "YLegacy", "IsClutch"
            ) FROM STDIN (FORMAT BINARY)
            """;

        var seen = new HashSet<int>(events.Count);
        var count = 0;

        await using var writer = await conn.BeginBinaryImportAsync(sql, ct);
        foreach (var e in events)
        {
            if (!seen.Add(e.ActionNumber))
                continue;

            await writer.StartRowAsync(ct);
            await writer.WriteAsync(TruncateReq(gameId, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(e.ActionNumber, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(e.Period, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(e.Clock, 24), NpgsqlDbType.Varchar, ct);
            await WriteNullableDoubleAsync(writer, e.SecondsRemaining, ct);
            await WriteNullableIntAsync(writer, e.TeamId, ct);
            await WriteNullableVarcharAsync(writer, e.TeamAbbreviation, 8, ct);
            await WriteNullableIntAsync(writer, e.PlayerId, ct);
            await WriteNullableVarcharAsync(writer, e.PlayerName, 120, ct);
            await writer.WriteAsync(TruncateReq(e.ActionType, 64), NpgsqlDbType.Varchar, ct);
            await WriteNullableVarcharAsync(writer, e.SubType, 64, ct);
            await writer.WriteAsync(TruncateReq(e.Description, 500), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(e.ScoreHome, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(e.ScoreAway, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(e.ScoreMargin, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(e.IsFieldGoal, NpgsqlDbType.Boolean, ct);
            await WriteNullableVarcharAsync(writer, e.ShotResult, 24, ct);
            await WriteNullableIntAsync(writer, e.XLegacy, ct);
            await WriteNullableIntAsync(writer, e.YLegacy, ct);
            await writer.WriteAsync(e.IsClutch, NpgsqlDbType.Boolean, ct);
            count++;
        }

        await writer.CompleteAsync(ct);
        return count;
    }

    public static async Task<int> CopyPlayerGameLogsAsync(
        NpgsqlConnection conn,
        string season,
        string seasonType,
        IReadOnlyList<PlayerGameLogRecord> logs,
        CancellationToken ct)
    {
        if (logs.Count == 0)
            return 0;

        const string sql = """
            COPY "PlayerGameLogs" (
                "Season", "SeasonType", "GameId", "GameDate", "Matchup", "WinLoss",
                "PlayerId", "PlayerName", "TeamId", "TeamAbbreviation", "Minutes",
                "Fgm", "Fga", "Fg3m", "Fg3a", "Ftm", "Fta", "Oreb", "Dreb", "Reb",
                "Ast", "Tov", "Stl", "Blk", "Pf", "Pts", "PlusMinus"
            ) FROM STDIN (FORMAT BINARY)
            """;

        var seen = new HashSet<(string, int)>(logs.Count);
        var count = 0;

        await using var writer = await conn.BeginBinaryImportAsync(sql, ct);
        foreach (var l in logs)
        {
            if (!seen.Add((l.GameId, l.PlayerId)))
                continue;

            await writer.StartRowAsync(ct);
            await writer.WriteAsync(TruncateReq(season, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(seasonType, 32), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(l.GameId, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(l.GameDate, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(l.Matchup, 32), NpgsqlDbType.Varchar, ct);
            await WriteNullableVarcharAsync(writer, l.WinLoss, 4, ct);
            await writer.WriteAsync(l.PlayerId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(l.PlayerName, 120), NpgsqlDbType.Varchar, ct);
            await WriteNullableIntAsync(writer, l.TeamId, ct);
            await writer.WriteAsync(TruncateReq(l.TeamAbbreviation, 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(l.Minutes, NpgsqlDbType.Double, ct);
            await writer.WriteAsync(l.Fgm, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Fga, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Fg3m, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Fg3a, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Ftm, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Fta, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Oreb, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Dreb, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Reb, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Ast, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Tov, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Stl, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Blk, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Pf, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.Pts, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(l.PlusMinus, NpgsqlDbType.Integer, ct);
            count++;
        }

        await writer.CompleteAsync(ct);
        return count;
    }

    public static async Task<int> CopyNhlPlayByPlayEventsAsync(
        NpgsqlConnection conn,
        string gameId,
        IReadOnlyList<NhlPbpEventRecord> events,
        CancellationToken ct)
    {
        if (events.Count == 0)
            return 0;

        const string sql = """
            COPY "NhlPlayByPlayEvents" (
                "GameId", "EventId", "Period", "TimeInPeriod", "TimeRemaining",
                "SecondsRemaining", "SituationCode", "TeamId", "TeamAbbreviation",
                "PlayerId", "PlayerName", "Assist1PlayerId", "Assist1PlayerName",
                "Assist2PlayerId", "Assist2PlayerName", "GoalieId", "EventType",
                "ShotType", "ZoneCode", "XCoord", "YCoord", "ScoreHome", "ScoreAway",
                "Description", "HasGoalReplay"
            ) FROM STDIN (FORMAT BINARY)
            """;

        var seen = new HashSet<int>(events.Count);
        var count = 0;

        await using var writer = await conn.BeginBinaryImportAsync(sql, ct);
        foreach (var r in events)
        {
            if (!seen.Add(r.EventId))
                continue;

            await writer.StartRowAsync(ct);
            await writer.WriteAsync(TruncateReq(gameId, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.EventId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.Period, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(r.TimeInPeriod, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.TimeRemaining, 16), NpgsqlDbType.Varchar, ct);
            await WriteNullableDoubleAsync(writer, r.SecondsRemaining, ct);
            await WriteNullableVarcharAsync(writer, r.SituationCode, 8, ct);
            await WriteNullableIntAsync(writer, r.TeamId, ct);
            await WriteNullableVarcharAsync(writer, r.TeamAbbreviation, 8, ct);
            await WriteNullableIntAsync(writer, r.PlayerId, ct);
            await WriteNullableVarcharAsync(writer, r.PlayerName, 120, ct);
            await WriteNullableIntAsync(writer, r.Assist1PlayerId, ct);
            await WriteNullableVarcharAsync(writer, r.Assist1PlayerName, 120, ct);
            await WriteNullableIntAsync(writer, r.Assist2PlayerId, ct);
            await WriteNullableVarcharAsync(writer, r.Assist2PlayerName, 120, ct);
            await WriteNullableIntAsync(writer, r.GoalieId, ct);
            await writer.WriteAsync(TruncateReq(r.EventType, 40), NpgsqlDbType.Varchar, ct);
            await WriteNullableVarcharAsync(writer, r.ShotType, 32, ct);
            await WriteNullableVarcharAsync(writer, r.ZoneCode, 8, ct);
            await WriteNullableIntAsync(writer, r.XCoord, ct);
            await WriteNullableIntAsync(writer, r.YCoord, ct);
            await writer.WriteAsync(r.ScoreHome, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.ScoreAway, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(r.Description, 500), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.HasGoalReplay, NpgsqlDbType.Boolean, ct);
            count++;
        }

        await writer.CompleteAsync(ct);
        return count;
    }

    public static async Task<int> CopyNhlShotsAsync(
        NpgsqlConnection conn,
        string season,
        IReadOnlyList<NhlShotRecord> shots,
        CancellationToken ct)
    {
        if (shots.Count == 0)
            return 0;

        const string sql = """
            COPY "NhlShots" (
                "Season", "GameId", "EventId", "GameDate", "Period", "TimeInPeriod",
                "TeamAbbreviation", "PlayerId", "PlayerName", "GoalieId", "GoalieName",
                "EventType", "ShotType", "ZoneCode", "SituationCode", "XCoord", "YCoord", "IsGoal"
            ) FROM STDIN (FORMAT BINARY)
            """;

        var seen = new HashSet<int>(shots.Count);
        var count = 0;

        await using var writer = await conn.BeginBinaryImportAsync(sql, ct);
        foreach (var r in shots)
        {
            if (!seen.Add(r.EventId))
                continue;

            await writer.StartRowAsync(ct);
            await writer.WriteAsync(TruncateReq(season, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.GameId, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.EventId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(r.GameDate, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.Period, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(r.TimeInPeriod, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.TeamAbbreviation, 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.PlayerId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(r.PlayerName, 120), NpgsqlDbType.Varchar, ct);
            await WriteNullableIntAsync(writer, r.GoalieId, ct);
            await WriteNullableVarcharAsync(writer, r.GoalieName, 120, ct);
            await writer.WriteAsync(TruncateReq(r.EventType, 32), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.ShotType, 32), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.ZoneCode, 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.SituationCode, 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.XCoord, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.YCoord, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.IsGoal, NpgsqlDbType.Boolean, ct);
            count++;
        }

        await writer.CompleteAsync(ct);
        return count;
    }

    public static async Task<int> CopyNhlShiftsAsync(
        NpgsqlConnection conn,
        IReadOnlyList<NhlShiftRecord> shifts,
        CancellationToken ct)
    {
        if (shifts.Count == 0)
            return 0;

        const string sql = """
            COPY "NhlShifts" (
                "GameId", "PlayerId", "PlayerName", "TeamAbbreviation", "Period",
                "ShiftNumber", "StartTime", "EndTime", "StartSeconds", "EndSeconds", "DurationSeconds"
            ) FROM STDIN (FORMAT BINARY)
            """;

        await using var writer = await conn.BeginBinaryImportAsync(sql, ct);
        foreach (var r in shifts)
        {
            await writer.StartRowAsync(ct);
            await writer.WriteAsync(TruncateReq(r.GameId, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.PlayerId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(r.PlayerName, 120), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.TeamAbbreviation, 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.Period, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.ShiftNumber, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(r.StartTime, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.EndTime, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.StartSeconds, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.EndSeconds, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.DurationSeconds, NpgsqlDbType.Integer, ct);
        }

        await writer.CompleteAsync(ct);
        return shifts.Count;
    }

    public static async Task<int> CopyNhlSkaterGameLogsAsync(
        NpgsqlConnection conn,
        string season,
        IReadOnlyList<NhlSkaterGameLogRecord> logs,
        CancellationToken ct)
    {
        if (logs.Count == 0)
            return 0;

        const string sql = """
            COPY "NhlSkaterGameLogs" (
                "Season", "GameId", "GameDate", "PlayerId", "PlayerName", "TeamAbbreviation",
                "OpponentAbbreviation", "IsHome", "Position", "Goals", "Assists", "Points",
                "PlusMinus", "PenaltyMinutes", "PowerPlayGoals", "ShorthandedGoals",
                "GameWinningGoals", "Shots", "ToiSeconds", "Shifts", "FaceoffWinPct", "Hits", "BlockedShots"
            ) FROM STDIN (FORMAT BINARY)
            """;

        var seen = new HashSet<(string, int)>(logs.Count);
        var count = 0;

        await using var writer = await conn.BeginBinaryImportAsync(sql, ct);
        foreach (var r in logs)
        {
            if (!seen.Add((r.GameId, r.PlayerId)))
                continue;

            await writer.StartRowAsync(ct);
            await writer.WriteAsync(TruncateReq(season, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.GameId, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.GameDate, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.PlayerId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(r.PlayerName, 120), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.TeamAbbreviation.ToUpperInvariant(), 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.OpponentAbbreviation.ToUpperInvariant(), 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.IsHome, NpgsqlDbType.Boolean, ct);
            await writer.WriteAsync(TruncateReq(r.Position, 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.Goals, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.Assists, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.Points, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.PlusMinus, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.PenaltyMinutes, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.PowerPlayGoals, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.ShorthandedGoals, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.GameWinningGoals, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.Shots, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.ToiSeconds, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.Shifts, NpgsqlDbType.Integer, ct);
            await WriteNullableDoubleAsync(writer, r.FaceoffWinPct, ct);
            await writer.WriteAsync(r.Hits, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.BlockedShots, NpgsqlDbType.Integer, ct);
            count++;
        }

        await writer.CompleteAsync(ct);
        return count;
    }

    public static async Task<int> CopyNhlGoalieGameLogsAsync(
        NpgsqlConnection conn,
        string season,
        IReadOnlyList<NhlGoalieGameLogRecord> logs,
        CancellationToken ct)
    {
        if (logs.Count == 0)
            return 0;

        const string sql = """
            COPY "NhlGoalieGameLogs" (
                "Season", "GameId", "GameDate", "PlayerId", "PlayerName", "TeamAbbreviation",
                "OpponentAbbreviation", "IsHome", "Decision", "ShotsAgainst", "Saves",
                "GoalsAgainst", "SavePct", "Shutout", "ToiSeconds"
            ) FROM STDIN (FORMAT BINARY)
            """;

        var seen = new HashSet<(string, int)>(logs.Count);
        var count = 0;

        await using var writer = await conn.BeginBinaryImportAsync(sql, ct);
        foreach (var r in logs)
        {
            if (!seen.Add((r.GameId, r.PlayerId)))
                continue;

            await writer.StartRowAsync(ct);
            await writer.WriteAsync(TruncateReq(season, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.GameId, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.GameDate, 16), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.PlayerId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(TruncateReq(r.PlayerName, 120), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.TeamAbbreviation.ToUpperInvariant(), 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(TruncateReq(r.OpponentAbbreviation.ToUpperInvariant(), 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.IsHome, NpgsqlDbType.Boolean, ct);
            await writer.WriteAsync(TruncateReq(r.Decision, 8), NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(r.ShotsAgainst, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.Saves, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(r.GoalsAgainst, NpgsqlDbType.Integer, ct);
            await WriteNullableDoubleAsync(writer, r.SavePct, ct);
            await writer.WriteAsync(r.Shutout, NpgsqlDbType.Boolean, ct);
            await writer.WriteAsync(r.ToiSeconds, NpgsqlDbType.Integer, ct);
            count++;
        }

        await writer.CompleteAsync(ct);
        return count;
    }

    private static string TruncateReq(string? value, int maxLen)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Length <= maxLen ? value : value[..maxLen];
    }

    private static Task WriteNullableVarcharAsync(NpgsqlBinaryImporter writer, string? value, int maxLen, CancellationToken ct)
    {
        if (value is null)
            return writer.WriteNullAsync(ct);
        var truncated = value.Length <= maxLen ? value : value[..maxLen];
        return writer.WriteAsync(truncated, NpgsqlDbType.Varchar, ct);
    }

    private static Task WriteNullableIntAsync(NpgsqlBinaryImporter writer, int? value, CancellationToken ct) =>
        value.HasValue
            ? writer.WriteAsync(value.Value, NpgsqlDbType.Integer, ct)
            : writer.WriteNullAsync(ct);

    private static Task WriteNullableDoubleAsync(NpgsqlBinaryImporter writer, double? value, CancellationToken ct) =>
        value.HasValue
            ? writer.WriteAsync(value.Value, NpgsqlDbType.Double, ct)
            : writer.WriteNullAsync(ct);
}
