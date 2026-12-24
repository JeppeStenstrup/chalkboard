using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261223211716_AddNhlSupport : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "FavoriteNhlPlayerIdsJson",
            table: "UserSettings",
            type: "TEXT",
            maxLength: 4000,
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string>(
            name: "FavoriteNhlTeamAbbreviation",
            table: "UserSettings",
            type: "TEXT",
            maxLength: 8,
            nullable: false,
            defaultValue: "NYR");

        migrationBuilder.AddColumn<string>(
            name: "FavoriteSport",
            table: "UserSettings",
            type: "TEXT",
            maxLength: 8,
            nullable: false,
            defaultValue: "NBA");

        migrationBuilder.CreateTable(
            name: "NhlGames",
            columns: table => new
            {
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                GameType = table.Column<int>(type: "INTEGER", nullable: false),
                GameDate = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                GameTimeUtc = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                GameStatus = table.Column<int>(type: "INTEGER", nullable: false),
                StatusText = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                HomeTeamId = table.Column<int>(type: "INTEGER", nullable: true),
                HomeTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                HomeScore = table.Column<int>(type: "INTEGER", nullable: true),
                AwayTeamId = table.Column<int>(type: "INTEGER", nullable: true),
                AwayTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                AwayScore = table.Column<int>(type: "INTEGER", nullable: true),
                ArenaName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                Broadcaster = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                LastPeriodType = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlGames", x => x.GameId);
            });

        migrationBuilder.CreateTable(
            name: "NhlGoalieSeasonStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                PlayerId = table.Column<int>(type: "INTEGER", nullable: false),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                GamesPlayed = table.Column<int>(type: "INTEGER", nullable: false),
                GamesStarted = table.Column<int>(type: "INTEGER", nullable: false),
                Wins = table.Column<int>(type: "INTEGER", nullable: false),
                Losses = table.Column<int>(type: "INTEGER", nullable: false),
                OtLosses = table.Column<int>(type: "INTEGER", nullable: false),
                GoalsAgainstAvg = table.Column<double>(type: "REAL", nullable: true),
                SavePct = table.Column<double>(type: "REAL", nullable: true),
                ShotsAgainst = table.Column<int>(type: "INTEGER", nullable: false),
                Saves = table.Column<int>(type: "INTEGER", nullable: false),
                GoalsAgainst = table.Column<int>(type: "INTEGER", nullable: false),
                Shutouts = table.Column<int>(type: "INTEGER", nullable: false),
                ToiSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                HeadshotUrl = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlGoalieSeasonStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlGoalReplays",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                EventId = table.Column<int>(type: "INTEGER", nullable: false),
                Period = table.Column<int>(type: "INTEGER", nullable: false),
                TimeInPeriod = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                ScorerPlayerId = table.Column<int>(type: "INTEGER", nullable: true),
                ScorerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                HomeTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                AwayTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                FrameCount = table.Column<int>(type: "INTEGER", nullable: false),
                FramesJson = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlGoalReplays", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlPlayByPlayEvents",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                EventId = table.Column<int>(type: "INTEGER", nullable: false),
                Period = table.Column<int>(type: "INTEGER", nullable: false),
                TimeInPeriod = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TimeRemaining = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                SecondsRemaining = table.Column<double>(type: "REAL", nullable: true),
                SituationCode = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true),
                TeamId = table.Column<int>(type: "INTEGER", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true),
                PlayerId = table.Column<int>(type: "INTEGER", nullable: true),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                Assist1PlayerId = table.Column<int>(type: "INTEGER", nullable: true),
                Assist1PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                Assist2PlayerId = table.Column<int>(type: "INTEGER", nullable: true),
                Assist2PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                GoalieId = table.Column<int>(type: "INTEGER", nullable: true),
                EventType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                ShotType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                ZoneCode = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true),
                XCoord = table.Column<int>(type: "INTEGER", nullable: true),
                YCoord = table.Column<int>(type: "INTEGER", nullable: true),
                ScoreHome = table.Column<int>(type: "INTEGER", nullable: false),
                ScoreAway = table.Column<int>(type: "INTEGER", nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                HasGoalReplay = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlPlayByPlayEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlPlayers",
            columns: table => new
            {
                PlayerId = table.Column<int>(type: "INTEGER", nullable: false),
                FullName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                Position = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                SweaterNumber = table.Column<int>(type: "INTEGER", nullable: true),
                ShootsCatches = table.Column<string>(type: "TEXT", maxLength: 4, nullable: true),
                HeightIn = table.Column<int>(type: "INTEGER", nullable: true),
                WeightLb = table.Column<int>(type: "INTEGER", nullable: true),
                BirthCountry = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                HeadshotUrl = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlPlayers", x => x.PlayerId);
            });

        migrationBuilder.CreateTable(
            name: "NhlShifts",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                PlayerId = table.Column<int>(type: "INTEGER", nullable: false),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                Period = table.Column<int>(type: "INTEGER", nullable: false),
                ShiftNumber = table.Column<int>(type: "INTEGER", nullable: false),
                StartTime = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                EndTime = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                StartSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                EndSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                DurationSeconds = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlShifts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlShots",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                EventId = table.Column<int>(type: "INTEGER", nullable: false),
                GameDate = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                Period = table.Column<int>(type: "INTEGER", nullable: false),
                TimeInPeriod = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                PlayerId = table.Column<int>(type: "INTEGER", nullable: false),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                GoalieId = table.Column<int>(type: "INTEGER", nullable: true),
                GoalieName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                EventType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                ShotType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                ZoneCode = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                SituationCode = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                XCoord = table.Column<int>(type: "INTEGER", nullable: false),
                YCoord = table.Column<int>(type: "INTEGER", nullable: false),
                IsGoal = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlShots", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlSkaterSeasonStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                PlayerId = table.Column<int>(type: "INTEGER", nullable: false),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                Position = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                GamesPlayed = table.Column<int>(type: "INTEGER", nullable: false),
                Goals = table.Column<int>(type: "INTEGER", nullable: false),
                Assists = table.Column<int>(type: "INTEGER", nullable: false),
                Points = table.Column<int>(type: "INTEGER", nullable: false),
                PlusMinus = table.Column<int>(type: "INTEGER", nullable: false),
                PenaltyMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                PowerPlayGoals = table.Column<int>(type: "INTEGER", nullable: false),
                ShorthandedGoals = table.Column<int>(type: "INTEGER", nullable: false),
                GameWinningGoals = table.Column<int>(type: "INTEGER", nullable: false),
                OvertimeGoals = table.Column<int>(type: "INTEGER", nullable: false),
                Shots = table.Column<int>(type: "INTEGER", nullable: false),
                ShootingPct = table.Column<double>(type: "REAL", nullable: true),
                AvgToiSeconds = table.Column<double>(type: "REAL", nullable: true),
                AvgShiftsPerGame = table.Column<double>(type: "REAL", nullable: true),
                FaceoffWinPct = table.Column<double>(type: "REAL", nullable: true),
                HeadshotUrl = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlSkaterSeasonStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlTeams",
            columns: table => new
            {
                Abbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                FullName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Nickname = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                City = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Conference = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Division = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                GamesPlayed = table.Column<int>(type: "INTEGER", nullable: false),
                Wins = table.Column<int>(type: "INTEGER", nullable: false),
                Losses = table.Column<int>(type: "INTEGER", nullable: false),
                OtLosses = table.Column<int>(type: "INTEGER", nullable: false),
                Points = table.Column<int>(type: "INTEGER", nullable: false),
                PointPct = table.Column<double>(type: "REAL", nullable: true),
                GoalsFor = table.Column<int>(type: "INTEGER", nullable: false),
                GoalsAgainst = table.Column<int>(type: "INTEGER", nullable: false),
                GoalDiff = table.Column<int>(type: "INTEGER", nullable: false),
                L10Wins = table.Column<int>(type: "INTEGER", nullable: false),
                L10Losses = table.Column<int>(type: "INTEGER", nullable: false),
                L10OtLosses = table.Column<int>(type: "INTEGER", nullable: false),
                StreakCode = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                StreakCount = table.Column<int>(type: "INTEGER", nullable: false),
                ConferenceRank = table.Column<int>(type: "INTEGER", nullable: false),
                DivisionRank = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlTeams", x => x.Abbreviation);
            });

        migrationBuilder.CreateIndex(
            name: "IX_NhlGames_Season_GameStatus_GameDate",
            table: "NhlGames",
            columns: new[] { "Season", "GameStatus", "GameDate" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlGoalieSeasonStats_Season_SeasonType_PlayerId",
            table: "NhlGoalieSeasonStats",
            columns: new[] { "Season", "SeasonType", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlGoalieSeasonStats_Season_TeamAbbreviation",
            table: "NhlGoalieSeasonStats",
            columns: new[] { "Season", "TeamAbbreviation" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlGoalReplays_GameId_EventId",
            table: "NhlGoalReplays",
            columns: new[] { "GameId", "EventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlPlayByPlayEvents_GameId_EventId",
            table: "NhlPlayByPlayEvents",
            columns: new[] { "GameId", "EventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlPlayers_TeamAbbreviation",
            table: "NhlPlayers",
            column: "TeamAbbreviation");

        migrationBuilder.CreateIndex(
            name: "IX_NhlShifts_GameId_PlayerId_Period_ShiftNumber",
            table: "NhlShifts",
            columns: new[] { "GameId", "PlayerId", "Period", "ShiftNumber" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlShots_GameId_EventId",
            table: "NhlShots",
            columns: new[] { "GameId", "EventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlShots_Season_PlayerId",
            table: "NhlShots",
            columns: new[] { "Season", "PlayerId" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlShots_Season_TeamAbbreviation",
            table: "NhlShots",
            columns: new[] { "Season", "TeamAbbreviation" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlSkaterSeasonStats_Season_SeasonType_PlayerId",
            table: "NhlSkaterSeasonStats",
            columns: new[] { "Season", "SeasonType", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlSkaterSeasonStats_Season_TeamAbbreviation",
            table: "NhlSkaterSeasonStats",
            columns: new[] { "Season", "TeamAbbreviation" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "NhlGames");

        migrationBuilder.DropTable(
            name: "NhlGoalieSeasonStats");

        migrationBuilder.DropTable(
            name: "NhlGoalReplays");

        migrationBuilder.DropTable(
            name: "NhlPlayByPlayEvents");

        migrationBuilder.DropTable(
            name: "NhlPlayers");

        migrationBuilder.DropTable(
            name: "NhlShifts");

        migrationBuilder.DropTable(
            name: "NhlShots");

        migrationBuilder.DropTable(
            name: "NhlSkaterSeasonStats");

        migrationBuilder.DropTable(
            name: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "FavoriteNhlPlayerIdsJson",
            table: "UserSettings");

        migrationBuilder.DropColumn(
            name: "FavoriteNhlTeamAbbreviation",
            table: "UserSettings");

        migrationBuilder.DropColumn(
            name: "FavoriteSport",
            table: "UserSettings");
    }
}
