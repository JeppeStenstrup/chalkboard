using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20270102115704_AddAdminDiagnosticsMaterializedView : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE MATERIALIZED VIEW admin_diagnostics_mv AS
            SELECT
                1::int AS "SingletonKey",
                (SELECT COUNT(*)::int FROM "Teams") AS "NbaTeams",
                (SELECT COUNT(*)::int FROM "Players") AS "NbaPlayers",
                (SELECT COUNT(*)::int FROM "ScheduledGames") AS "NbaScheduledGames",
                (SELECT COUNT(*)::int FROM "Games") AS "NbaGames",
                (SELECT COUNT(*)::int FROM "PlayerGameLogs") AS "NbaPlayerGameLogs",
                (SELECT COUNT(*)::int FROM "Shots") AS "NbaShots",
                (SELECT COUNT(*)::int FROM "PlayByPlayEvents") AS "NbaPlayByPlayEvents",
                (SELECT COUNT(*)::int FROM "NbaTeamDnaStats") AS "NbaTeamDnaStats",
                (SELECT COUNT(*)::int FROM "PlayerInjuries") AS "NbaInjuries",
                (SELECT COUNT(*)::int FROM "NhlTeams") AS "NhlTeams",
                (SELECT COUNT(*)::int FROM "NhlPlayers") AS "NhlPlayers",
                (SELECT COUNT(*)::int FROM "NhlGames") AS "NhlGames",
                (SELECT COUNT(*)::int FROM "NhlSkaterGameLogs") AS "NhlSkaterGameLogs",
                (SELECT COUNT(*)::int FROM "NhlGoalieGameLogs") AS "NhlGoalieGameLogs",
                (SELECT COUNT(*)::int FROM "NhlShots") AS "NhlShots",
                (SELECT COUNT(*)::int FROM "NhlPlayByPlayEvents") AS "NhlPlayByPlayEvents",
                (SELECT COUNT(*)::int FROM "NhlGoalReplays") AS "NhlGoalReplays",
                (SELECT COUNT(*)::int FROM "NhlPlayerInjuries") AS "NhlInjuries",
                (SELECT COUNT(*)::int FROM "IngestedFiles") AS "IngestedFiles",
                (SELECT COUNT(*)::int FROM "TeamDnaSnapshots") AS "TeamDnaSnapshots",
                (SELECT COUNT(*)::int FROM "GamePredictionSnapshots") AS "PredictionSnapshots",
                (SELECT COUNT(*)::int FROM "GamePredictionSnapshots" WHERE "IsGraded") AS "GradedPredictionSnapshots",
                (SELECT COUNT(*)::int FROM "UsageEvents") AS "UsageEvents",
                (SELECT COUNT(*)::int FROM "UsageDailyRollups") AS "UsageDailyRollups",
                (SELECT COUNT(*)::int FROM "ScraperRuns") AS "ScraperRuns",
                (SELECT COUNT(DISTINCT "TeamAbbreviation")::int FROM "NbaTeamDnaStats") AS "DistinctNbaDnaTeams",
                (SELECT COUNT(*)::int FROM "Games" WHERE "HomeScore" IS NOT NULL AND "AwayScore" IS NOT NULL) AS "CompletedNbaGames",
                (SELECT COUNT(*)::int FROM "Games" g WHERE g."HomeScore" IS NOT NULL AND g."AwayScore" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "PlayByPlayEvents" e WHERE e."GameId" = g."GameId")) AS "NbaMissingPbp",
                (SELECT COUNT(*)::int FROM "Games" g WHERE g."HomeScore" IS NOT NULL AND g."AwayScore" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "PlayerGameLogs" l WHERE l."GameId" = g."GameId")) AS "NbaMissingLogs",
                (SELECT COUNT(*)::int FROM "Games" g WHERE g."HomeScore" IS NOT NULL AND g."AwayScore" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "Shots" s WHERE s."GameId" = g."GameId")) AS "NbaMissingShots",
                (SELECT COUNT(*)::int FROM "NhlGames" WHERE "GameStatus" = 3) AS "CompletedNhlGames",
                (SELECT COUNT(*)::int FROM "NhlGames" g WHERE g."GameStatus" = 3 AND NOT EXISTS (SELECT 1 FROM "NhlPlayByPlayEvents" e WHERE e."GameId" = g."GameId")) AS "NhlMissingPbp",
                (SELECT COUNT(*)::int FROM "NhlGames" g WHERE g."GameStatus" = 3 AND NOT EXISTS (SELECT 1 FROM "NhlSkaterGameLogs" l WHERE l."GameId" = g."GameId")) AS "NhlMissingLogs",
                (SELECT COUNT(*)::int FROM "NhlGames" g WHERE g."GameStatus" = 3 AND NOT EXISTS (SELECT 1 FROM "NhlShots" s WHERE s."GameId" = g."GameId")) AS "NhlMissingShots",
                (SELECT COUNT(*)::int FROM "NhlGames" g WHERE g."GameStatus" = 3 AND EXISTS (SELECT 1 FROM "NhlGoalReplays" r WHERE r."GameId" = g."GameId")) AS "NhlGamesWithReplays",
                (SELECT COUNT(*)::int FROM "GamePredictionSnapshots" s
                 WHERE NOT s."IsGraded"
                   AND (
                     (UPPER(s."Sport") = 'NHL' AND EXISTS (SELECT 1 FROM "NhlGames" g WHERE g."GameId" = s."GameId" AND g."GameStatus" = 3))
                     OR
                     (UPPER(s."Sport") <> 'NHL' AND EXISTS (SELECT 1 FROM "Games" g WHERE g."GameId" = s."GameId" AND g."HomeScore" IS NOT NULL AND g."AwayScore" IS NOT NULL))
                   )) AS "PastDueUngradedPredictions",
                (SELECT COUNT(*)::int FROM "GamePredictionSnapshots" WHERE "IsGraded" AND UPPER("Sport") <> 'NHL') AS "NbaGradedPredictions",
                (SELECT COUNT(*)::int FROM "GamePredictionSnapshots" WHERE "IsGraded" AND UPPER("Sport") = 'NHL') AS "NhlGradedPredictions",
                (SELECT MAX("IngestedUtc") FROM "IngestedFiles"
                 WHERE NOT (
                   LOWER("RelativePath") LIKE 'nhl/%'
                   OR LOWER("Dataset") LIKE 'nhl\_%' ESCAPE '\'
                   OR LOWER("Dataset") IN ('skater_season_stats', 'goalie_season_stats')
                 )) AS "LatestNbaIngestUtc",
                (SELECT MAX("IngestedUtc") FROM "IngestedFiles"
                 WHERE (
                   LOWER("RelativePath") LIKE 'nhl/%'
                   OR LOWER("Dataset") LIKE 'nhl\_%' ESCAPE '\'
                   OR LOWER("Dataset") IN ('skater_season_stats', 'goalie_season_stats')
                 )) AS "LatestNhlIngestUtc",
                (SELECT MAX("IngestedUtc") FROM "IngestedFiles") AS "LatestOverallIngestUtc",
                (SELECT MAX("IngestedUtc") FROM "PlayerInjuries") AS "LatestNbaInjuryUtc",
                (SELECT MAX("IngestedUtc") FROM "NhlPlayerInjuries") AS "LatestNhlInjuryUtc",
                (SELECT MAX("CapturedUtc") FROM "TeamDnaSnapshots") AS "LatestDnaSnapshotUtc",
                NOW() AS "ComputedUtc";

            CREATE UNIQUE INDEX "IX_admin_diagnostics_mv_SingletonKey"
                ON admin_diagnostics_mv ("SingletonKey");
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP MATERIALIZED VIEW IF EXISTS admin_diagnostics_mv;");
    }
}
