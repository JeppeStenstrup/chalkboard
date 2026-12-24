using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261224115828_AddTeamDnaAndPredictionSnapshots : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "TonightSlateLayout",
            table: "UserSettings",
            type: "TEXT",
            maxLength: 32,
            nullable: false,
            defaultValue: "FavoriteSpotlight");

        migrationBuilder.CreateTable(
            name: "GamePredictionSnapshots",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Sport = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                GameDate = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                AwayTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                HomeTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                CapturedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                HomeWinProbabilityPct = table.Column<double>(type: "REAL", nullable: false),
                AwayWinProbabilityPct = table.Column<double>(type: "REAL", nullable: false),
                ProjectedHomeMargin = table.Column<double>(type: "REAL", nullable: false),
                MarginUnit = table.Column<string>(type: "TEXT", maxLength: 12, nullable: false),
                ConfidenceLabel = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                FavoredTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                VolatilityScore = table.Column<double>(type: "REAL", nullable: false),
                VolatilityLabel = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                DnaClashHomeDelta = table.Column<double>(type: "REAL", nullable: false),
                PredictionJson = table.Column<string>(type: "TEXT", nullable: false),
                KeysJson = table.Column<string>(type: "TEXT", nullable: false),
                AwayDnaJson = table.Column<string>(type: "TEXT", nullable: false),
                HomeDnaJson = table.Column<string>(type: "TEXT", nullable: false),
                IsGraded = table.Column<bool>(type: "INTEGER", nullable: false),
                ActualAwayScore = table.Column<int>(type: "INTEGER", nullable: true),
                ActualHomeScore = table.Column<int>(type: "INTEGER", nullable: true),
                PredictionCorrect = table.Column<bool>(type: "INTEGER", nullable: true),
                WasUpset = table.Column<bool>(type: "INTEGER", nullable: true),
                GradedUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GamePredictionSnapshots", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NbaTeamDnaStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                TeamId = table.Column<int>(type: "INTEGER", nullable: false),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                TeamName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                GamesPlayed = table.Column<int>(type: "INTEGER", nullable: false),
                Wins = table.Column<int>(type: "INTEGER", nullable: false),
                Losses = table.Column<int>(type: "INTEGER", nullable: false),
                OffRating = table.Column<double>(type: "REAL", nullable: true),
                DefRating = table.Column<double>(type: "REAL", nullable: true),
                NetRating = table.Column<double>(type: "REAL", nullable: true),
                Pace = table.Column<double>(type: "REAL", nullable: true),
                EfgPct = table.Column<double>(type: "REAL", nullable: true),
                TsPct = table.Column<double>(type: "REAL", nullable: true),
                AstPct = table.Column<double>(type: "REAL", nullable: true),
                OrebPct = table.Column<double>(type: "REAL", nullable: true),
                DrebPct = table.Column<double>(type: "REAL", nullable: true),
                TovPct = table.Column<double>(type: "REAL", nullable: true),
                PtsPerGame = table.Column<double>(type: "REAL", nullable: true),
                Fg3aRatePct = table.Column<double>(type: "REAL", nullable: true),
                Fg3Pct = table.Column<double>(type: "REAL", nullable: true),
                FtRatePct = table.Column<double>(type: "REAL", nullable: true),
                StlPerGame = table.Column<double>(type: "REAL", nullable: true),
                BlkPerGame = table.Column<double>(type: "REAL", nullable: true),
                OppPtsPerGame = table.Column<double>(type: "REAL", nullable: true),
                OppEfgPct = table.Column<double>(type: "REAL", nullable: true),
                OppFg3aRatePct = table.Column<double>(type: "REAL", nullable: true),
                OppFg3Pct = table.Column<double>(type: "REAL", nullable: true),
                OppFtRatePct = table.Column<double>(type: "REAL", nullable: true),
                OppTovPerGame = table.Column<double>(type: "REAL", nullable: true),
                OppOrebPerGame = table.Column<double>(type: "REAL", nullable: true),
                OffRimFreqPct = table.Column<double>(type: "REAL", nullable: true),
                OffRimFgPct = table.Column<double>(type: "REAL", nullable: true),
                OffPaintNonRaFreqPct = table.Column<double>(type: "REAL", nullable: true),
                OffPaintNonRaFgPct = table.Column<double>(type: "REAL", nullable: true),
                OffMidFreqPct = table.Column<double>(type: "REAL", nullable: true),
                OffMidFgPct = table.Column<double>(type: "REAL", nullable: true),
                OffCorner3FreqPct = table.Column<double>(type: "REAL", nullable: true),
                OffCorner3FgPct = table.Column<double>(type: "REAL", nullable: true),
                OffAtb3FreqPct = table.Column<double>(type: "REAL", nullable: true),
                OffAtb3FgPct = table.Column<double>(type: "REAL", nullable: true),
                OppRimFreqPct = table.Column<double>(type: "REAL", nullable: true),
                OppRimFgPct = table.Column<double>(type: "REAL", nullable: true),
                OppPaintNonRaFreqPct = table.Column<double>(type: "REAL", nullable: true),
                OppPaintNonRaFgPct = table.Column<double>(type: "REAL", nullable: true),
                OppMidFreqPct = table.Column<double>(type: "REAL", nullable: true),
                OppMidFgPct = table.Column<double>(type: "REAL", nullable: true),
                OppCorner3FreqPct = table.Column<double>(type: "REAL", nullable: true),
                OppCorner3FgPct = table.Column<double>(type: "REAL", nullable: true),
                OppAtb3FreqPct = table.Column<double>(type: "REAL", nullable: true),
                OppAtb3FgPct = table.Column<double>(type: "REAL", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NbaTeamDnaStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TeamDnaSnapshots",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Sport = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                TeamFullName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                SnapshotDate = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                SummaryTagline = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                VolatilityScore = table.Column<double>(type: "REAL", nullable: false),
                VolatilityLabel = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                ArchetypesJson = table.Column<string>(type: "TEXT", nullable: false),
                AxesJson = table.Column<string>(type: "TEXT", nullable: false),
                CapturedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamDnaSnapshots", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_GamePredictionSnapshots_Sport_GameId",
            table: "GamePredictionSnapshots",
            columns: new[] { "Sport", "GameId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GamePredictionSnapshots_Sport_Season_GameDate",
            table: "GamePredictionSnapshots",
            columns: new[] { "Sport", "Season", "GameDate" });

        migrationBuilder.CreateIndex(
            name: "IX_NbaTeamDnaStats_Season_SeasonType_TeamAbbreviation",
            table: "NbaTeamDnaStats",
            columns: new[] { "Season", "SeasonType", "TeamAbbreviation" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TeamDnaSnapshots_Sport_Season_SnapshotDate",
            table: "TeamDnaSnapshots",
            columns: new[] { "Sport", "Season", "SnapshotDate" });

        migrationBuilder.CreateIndex(
            name: "IX_TeamDnaSnapshots_Sport_Season_TeamAbbreviation_SnapshotDate",
            table: "TeamDnaSnapshots",
            columns: new[] { "Sport", "Season", "TeamAbbreviation", "SnapshotDate" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "GamePredictionSnapshots");

        migrationBuilder.DropTable(
            name: "NbaTeamDnaStats");

        migrationBuilder.DropTable(
            name: "TeamDnaSnapshots");

        migrationBuilder.DropColumn(
            name: "TonightSlateLayout",
            table: "UserSettings");
    }
}
