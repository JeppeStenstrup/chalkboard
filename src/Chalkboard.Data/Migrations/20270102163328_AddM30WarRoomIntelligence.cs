using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20270102163328_AddM30WarRoomIntelligence : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "LiveGameStates",
            columns: table => new
            {
                GameKey = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Sport = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                AwayTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                HomeTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                AwayScore = table.Column<int>(type: "integer", nullable: true),
                HomeScore = table.Column<int>(type: "integer", nullable: true),
                GameStatus = table.Column<int>(type: "integer", nullable: false),
                StatusText = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Period = table.Column<int>(type: "integer", nullable: true),
                Clock = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                IsClutch = table.Column<bool>(type: "boolean", nullable: false),
                ClutchLabel = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                UpdatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LiveGameStates", x => x.GameKey);
            });

        migrationBuilder.CreateTable(
            name: "ModelCalibrationSnapshots",
            columns: table => new
            {
                Sport = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TotalGraded = table.Column<int>(type: "integer", nullable: false),
                CorrectCount = table.Column<int>(type: "integer", nullable: false),
                AccuracyPct = table.Column<double>(type: "double precision", nullable: false),
                BrierScore = table.Column<double>(type: "double precision", nullable: false),
                LogLoss = table.Column<double>(type: "double precision", nullable: false),
                HomePickAccuracyPct = table.Column<double>(type: "double precision", nullable: false),
                AwayPickAccuracyPct = table.Column<double>(type: "double precision", nullable: false),
                HomePredictedRatePct = table.Column<double>(type: "double precision", nullable: false),
                HomeActualWinRatePct = table.Column<double>(type: "double precision", nullable: false),
                UpsetRatePct = table.Column<double>(type: "double precision", nullable: false),
                BucketsJson = table.Column<string>(type: "text", nullable: false),
                TrendJson = table.Column<string>(type: "text", nullable: false),
                ComputedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModelCalibrationSnapshots", x => x.Sport);
            });

        migrationBuilder.CreateTable(
            name: "NotableMoments",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                MomentKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Sport = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Severity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                OpponentAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                Detail = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                MetricBadge = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                DetectedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotableMoments", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_LiveGameStates_Sport_GameDate",
            table: "LiveGameStates",
            columns: new[] { "Sport", "GameDate" });

        migrationBuilder.CreateIndex(
            name: "IX_LiveGameStates_Sport_GameStatus",
            table: "LiveGameStates",
            columns: new[] { "Sport", "GameStatus" });

        migrationBuilder.CreateIndex(
            name: "IX_NotableMoments_MomentKey",
            table: "NotableMoments",
            column: "MomentKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NotableMoments_Sport_DetectedUtc",
            table: "NotableMoments",
            columns: new[] { "Sport", "DetectedUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_NotableMoments_Sport_GameDate",
            table: "NotableMoments",
            columns: new[] { "Sport", "GameDate" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "LiveGameStates");

        migrationBuilder.DropTable(
            name: "ModelCalibrationSnapshots");

        migrationBuilder.DropTable(
            name: "NotableMoments");
    }
}
