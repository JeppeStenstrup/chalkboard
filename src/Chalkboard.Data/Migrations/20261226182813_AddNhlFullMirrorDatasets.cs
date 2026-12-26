using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261226182813_AddNhlFullMirrorDatasets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AwayLosses",
            table: "NhlTeams",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "AwayOtLosses",
            table: "NhlTeams",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "AwayWins",
            table: "NhlTeams",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<double>(
            name: "FaceoffWinPct",
            table: "NhlTeams",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "HomeLosses",
            table: "NhlTeams",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "HomeOtLosses",
            table: "NhlTeams",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "HomeWins",
            table: "NhlTeams",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<double>(
            name: "PenaltyKillPct",
            table: "NhlTeams",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "PowerPlayPct",
            table: "NhlTeams",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "ShotsAgainstPerGame",
            table: "NhlTeams",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "ShotsForPerGame",
            table: "NhlTeams",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HighlightVideoTitle",
            table: "NhlGames",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HighlightVideoUrl",
            table: "NhlGames",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "NhlGoalieGameLogs",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                OpponentAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                IsHome = table.Column<bool>(type: "boolean", nullable: false),
                Decision = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                ShotsAgainst = table.Column<int>(type: "integer", nullable: false),
                Saves = table.Column<int>(type: "integer", nullable: false),
                GoalsAgainst = table.Column<int>(type: "integer", nullable: false),
                SavePct = table.Column<double>(type: "double precision", nullable: true),
                Shutout = table.Column<bool>(type: "boolean", nullable: false),
                ToiSeconds = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlGoalieGameLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlPlayerInjuries",
            columns: table => new
            {
                InjuryId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                TeamName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Position = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                InjuryType = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                ReturnDate = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ShortComment = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
                UpdatedUtc = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                IngestedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlPlayerInjuries", x => x.InjuryId);
            });

        migrationBuilder.CreateTable(
            name: "NhlSkaterGameLogs",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                OpponentAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                IsHome = table.Column<bool>(type: "boolean", nullable: false),
                Position = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Goals = table.Column<int>(type: "integer", nullable: false),
                Assists = table.Column<int>(type: "integer", nullable: false),
                Points = table.Column<int>(type: "integer", nullable: false),
                PlusMinus = table.Column<int>(type: "integer", nullable: false),
                PenaltyMinutes = table.Column<int>(type: "integer", nullable: false),
                PowerPlayGoals = table.Column<int>(type: "integer", nullable: false),
                ShorthandedGoals = table.Column<int>(type: "integer", nullable: false),
                GameWinningGoals = table.Column<int>(type: "integer", nullable: false),
                Shots = table.Column<int>(type: "integer", nullable: false),
                ToiSeconds = table.Column<int>(type: "integer", nullable: false),
                Shifts = table.Column<int>(type: "integer", nullable: false),
                FaceoffWinPct = table.Column<double>(type: "double precision", nullable: true),
                Hits = table.Column<int>(type: "integer", nullable: false),
                BlockedShots = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlSkaterGameLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlTeamGameLogs",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                OpponentAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                IsHome = table.Column<bool>(type: "boolean", nullable: false),
                GoalsFor = table.Column<int>(type: "integer", nullable: false),
                GoalsAgainst = table.Column<int>(type: "integer", nullable: false),
                ShotsFor = table.Column<int>(type: "integer", nullable: false),
                ShotsAgainst = table.Column<int>(type: "integer", nullable: false),
                PpGoals = table.Column<int>(type: "integer", nullable: false),
                PpOpportunities = table.Column<int>(type: "integer", nullable: false),
                PkGoalsAgainst = table.Column<int>(type: "integer", nullable: false),
                PkTimesShorthanded = table.Column<int>(type: "integer", nullable: false),
                FaceoffWinPct = table.Column<double>(type: "double precision", nullable: true),
                Won = table.Column<bool>(type: "boolean", nullable: false),
                OtLoss = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlTeamGameLogs", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_NhlGoalieGameLogs_GameId_PlayerId",
            table: "NhlGoalieGameLogs",
            columns: new[] { "GameId", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlGoalieGameLogs_Season_TeamAbbreviation_GameDate",
            table: "NhlGoalieGameLogs",
            columns: new[] { "Season", "TeamAbbreviation", "GameDate" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlPlayerInjuries_TeamAbbreviation",
            table: "NhlPlayerInjuries",
            column: "TeamAbbreviation");

        migrationBuilder.CreateIndex(
            name: "IX_NhlSkaterGameLogs_GameId_PlayerId",
            table: "NhlSkaterGameLogs",
            columns: new[] { "GameId", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlSkaterGameLogs_Season_PlayerId",
            table: "NhlSkaterGameLogs",
            columns: new[] { "Season", "PlayerId" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlSkaterGameLogs_Season_TeamAbbreviation_GameDate",
            table: "NhlSkaterGameLogs",
            columns: new[] { "Season", "TeamAbbreviation", "GameDate" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlTeamGameLogs_GameId_TeamAbbreviation",
            table: "NhlTeamGameLogs",
            columns: new[] { "GameId", "TeamAbbreviation" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlTeamGameLogs_Season_TeamAbbreviation_GameDate",
            table: "NhlTeamGameLogs",
            columns: new[] { "Season", "TeamAbbreviation", "GameDate" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "NhlGoalieGameLogs");

        migrationBuilder.DropTable(
            name: "NhlPlayerInjuries");

        migrationBuilder.DropTable(
            name: "NhlSkaterGameLogs");

        migrationBuilder.DropTable(
            name: "NhlTeamGameLogs");

        migrationBuilder.DropColumn(
            name: "AwayLosses",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "AwayOtLosses",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "AwayWins",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "FaceoffWinPct",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "HomeLosses",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "HomeOtLosses",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "HomeWins",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "PenaltyKillPct",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "PowerPlayPct",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "ShotsAgainstPerGame",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "ShotsForPerGame",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "HighlightVideoTitle",
            table: "NhlGames");

        migrationBuilder.DropColumn(
            name: "HighlightVideoUrl",
            table: "NhlGames");
    }
}
