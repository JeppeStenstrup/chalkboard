using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261221223433_InitialSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Games",
            columns: table => new
            {
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                GameDate = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                HomeTeamId = table.Column<int>(type: "INTEGER", nullable: true),
                HomeTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true),
                HomeScore = table.Column<int>(type: "INTEGER", nullable: true),
                AwayTeamId = table.Column<int>(type: "INTEGER", nullable: true),
                AwayTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true),
                AwayScore = table.Column<int>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Games", x => x.GameId);
            });

        migrationBuilder.CreateTable(
            name: "IngestedFiles",
            columns: table => new
            {
                RelativePath = table.Column<string>(type: "TEXT", maxLength: 260, nullable: false),
                Dataset = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                Sha256 = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                RecordCount = table.Column<int>(type: "INTEGER", nullable: false),
                IngestedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IngestedFiles", x => x.RelativePath);
            });

        migrationBuilder.CreateTable(
            name: "PlayDefinitions",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Slug = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Category = table.Column<string>(type: "TEXT", maxLength: 48, nullable: false),
                Difficulty = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                Summary = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                SynergyPlayType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                DefinitionJson = table.Column<string>(type: "TEXT", nullable: false),
                UpdatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayDefinitions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Players",
            columns: table => new
            {
                PlayerId = table.Column<int>(type: "INTEGER", nullable: false),
                FullName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                TeamId = table.Column<int>(type: "INTEGER", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                FromYear = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true),
                ToYear = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Players", x => x.PlayerId);
            });

        migrationBuilder.CreateTable(
            name: "PlayTypeStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                EntityType = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TeamId = table.Column<int>(type: "INTEGER", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                TeamName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                PlayerId = table.Column<int>(type: "INTEGER", nullable: true),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                PlayType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                TypeGrouping = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                GamesPlayed = table.Column<int>(type: "INTEGER", nullable: false),
                PossessionsPerGame = table.Column<double>(type: "REAL", nullable: true),
                FrequencyPct = table.Column<double>(type: "REAL", nullable: true),
                PointsPerPossession = table.Column<double>(type: "REAL", nullable: true),
                FgPct = table.Column<double>(type: "REAL", nullable: true),
                EfgPct = table.Column<double>(type: "REAL", nullable: true),
                PointsPerGame = table.Column<double>(type: "REAL", nullable: true),
                Percentile = table.Column<double>(type: "REAL", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayTypeStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Shots",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                GameEventId = table.Column<int>(type: "INTEGER", nullable: false),
                GameDate = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                PlayerId = table.Column<int>(type: "INTEGER", nullable: false),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                TeamId = table.Column<int>(type: "INTEGER", nullable: false),
                Period = table.Column<int>(type: "INTEGER", nullable: false),
                MinutesRemaining = table.Column<int>(type: "INTEGER", nullable: false),
                SecondsRemaining = table.Column<int>(type: "INTEGER", nullable: false),
                ActionType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                ShotType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                ShotZoneBasic = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                ShotZoneArea = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                ShotZoneRange = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                ShotDistance = table.Column<int>(type: "INTEGER", nullable: false),
                LocX = table.Column<int>(type: "INTEGER", nullable: false),
                LocY = table.Column<int>(type: "INTEGER", nullable: false),
                Made = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Shots", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Teams",
            columns: table => new
            {
                TeamId = table.Column<int>(type: "INTEGER", nullable: false),
                Abbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                FullName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Nickname = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                City = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                State = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                YearFounded = table.Column<int>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Teams", x => x.TeamId);
            });

        migrationBuilder.CreateTable(
            name: "PlayByPlayEvents",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                ActionNumber = table.Column<int>(type: "INTEGER", nullable: false),
                Period = table.Column<int>(type: "INTEGER", nullable: false),
                Clock = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                SecondsRemaining = table.Column<double>(type: "REAL", nullable: true),
                TeamId = table.Column<int>(type: "INTEGER", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true),
                PlayerId = table.Column<int>(type: "INTEGER", nullable: true),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                ActionType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                SubType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                ScoreHome = table.Column<int>(type: "INTEGER", nullable: false),
                ScoreAway = table.Column<int>(type: "INTEGER", nullable: false),
                ScoreMargin = table.Column<int>(type: "INTEGER", nullable: false),
                IsFieldGoal = table.Column<bool>(type: "INTEGER", nullable: false),
                ShotResult = table.Column<string>(type: "TEXT", maxLength: 24, nullable: true),
                XLegacy = table.Column<int>(type: "INTEGER", nullable: true),
                YLegacy = table.Column<int>(type: "INTEGER", nullable: true),
                IsClutch = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayByPlayEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlayByPlayEvents_Games_GameId",
                    column: x => x.GameId,
                    principalTable: "Games",
                    principalColumn: "GameId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PlayMasteries",
            columns: table => new
            {
                PlayDefinitionId = table.Column<int>(type: "INTEGER", nullable: false),
                TotalAttempts = table.Column<int>(type: "INTEGER", nullable: false),
                CorrectAttempts = table.Column<int>(type: "INTEGER", nullable: false),
                Streak = table.Column<int>(type: "INTEGER", nullable: false),
                EaseFactor = table.Column<double>(type: "REAL", nullable: false),
                IntervalDays = table.Column<int>(type: "INTEGER", nullable: false),
                LastReviewedUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                NextReviewUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayMasteries", x => x.PlayDefinitionId);
                table.ForeignKey(
                    name: "FK_PlayMasteries_PlayDefinitions_PlayDefinitionId",
                    column: x => x.PlayDefinitionId,
                    principalTable: "PlayDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PossessionTags",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                ActionNumber = table.Column<int>(type: "INTEGER", nullable: false),
                PlayDefinitionId = table.Column<int>(type: "INTEGER", nullable: true),
                TagLabel = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PossessionTags", x => x.Id);
                table.ForeignKey(
                    name: "FK_PossessionTags_PlayDefinitions_PlayDefinitionId",
                    column: x => x.PlayDefinitionId,
                    principalTable: "PlayDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "QuizAttempts",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                PlayDefinitionId = table.Column<int>(type: "INTEGER", nullable: false),
                QuizMode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                IsCorrect = table.Column<bool>(type: "INTEGER", nullable: false),
                SelectedAnswer = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                CorrectAnswer = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                ResponseTimeMs = table.Column<int>(type: "INTEGER", nullable: true),
                AttemptedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuizAttempts", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuizAttempts_PlayDefinitions_PlayDefinitionId",
                    column: x => x.PlayDefinitionId,
                    principalTable: "PlayDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Games_GameDate",
            table: "Games",
            column: "GameDate");

        migrationBuilder.CreateIndex(
            name: "IX_PlayByPlayEvents_GameId_ActionNumber",
            table: "PlayByPlayEvents",
            columns: new[] { "GameId", "ActionNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayByPlayEvents_GameId_IsClutch",
            table: "PlayByPlayEvents",
            columns: new[] { "GameId", "IsClutch" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayDefinitions_Slug",
            table: "PlayDefinitions",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayDefinitions_SynergyPlayType",
            table: "PlayDefinitions",
            column: "SynergyPlayType");

        migrationBuilder.CreateIndex(
            name: "IX_Players_TeamId",
            table: "Players",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_PlayMasteries_NextReviewUtc",
            table: "PlayMasteries",
            column: "NextReviewUtc");

        migrationBuilder.CreateIndex(
            name: "IX_PlayTypeStats_Season_EntityType_TeamAbbreviation_PlayType",
            table: "PlayTypeStats",
            columns: new[] { "Season", "EntityType", "TeamAbbreviation", "PlayType" });

        migrationBuilder.CreateIndex(
            name: "IX_PossessionTags_GameId_ActionNumber",
            table: "PossessionTags",
            columns: new[] { "GameId", "ActionNumber" });

        migrationBuilder.CreateIndex(
            name: "IX_PossessionTags_PlayDefinitionId",
            table: "PossessionTags",
            column: "PlayDefinitionId");

        migrationBuilder.CreateIndex(
            name: "IX_QuizAttempts_PlayDefinitionId_AttemptedUtc",
            table: "QuizAttempts",
            columns: new[] { "PlayDefinitionId", "AttemptedUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Shots_GameId_GameEventId",
            table: "Shots",
            columns: new[] { "GameId", "GameEventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Shots_Season_PlayerId",
            table: "Shots",
            columns: new[] { "Season", "PlayerId" });

        migrationBuilder.CreateIndex(
            name: "IX_Shots_Season_TeamId",
            table: "Shots",
            columns: new[] { "Season", "TeamId" });

        migrationBuilder.CreateIndex(
            name: "IX_Teams_Abbreviation",
            table: "Teams",
            column: "Abbreviation",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "IngestedFiles");

        migrationBuilder.DropTable(
            name: "PlayByPlayEvents");

        migrationBuilder.DropTable(
            name: "Players");

        migrationBuilder.DropTable(
            name: "PlayMasteries");

        migrationBuilder.DropTable(
            name: "PlayTypeStats");

        migrationBuilder.DropTable(
            name: "PossessionTags");

        migrationBuilder.DropTable(
            name: "QuizAttempts");

        migrationBuilder.DropTable(
            name: "Shots");

        migrationBuilder.DropTable(
            name: "Teams");

        migrationBuilder.DropTable(
            name: "Games");

        migrationBuilder.DropTable(
            name: "PlayDefinitions");
    }
}
