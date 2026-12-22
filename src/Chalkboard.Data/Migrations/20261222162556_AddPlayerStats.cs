using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261222162556_AddPlayerStats : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PlayerGameLogs",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                GameDate = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                Matchup = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                WinLoss = table.Column<string>(type: "TEXT", maxLength: 4, nullable: true),
                PlayerId = table.Column<int>(type: "INTEGER", nullable: false),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                TeamId = table.Column<int>(type: "INTEGER", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                Minutes = table.Column<double>(type: "REAL", nullable: false),
                Fgm = table.Column<int>(type: "INTEGER", nullable: false),
                Fga = table.Column<int>(type: "INTEGER", nullable: false),
                Fg3m = table.Column<int>(type: "INTEGER", nullable: false),
                Fg3a = table.Column<int>(type: "INTEGER", nullable: false),
                Ftm = table.Column<int>(type: "INTEGER", nullable: false),
                Fta = table.Column<int>(type: "INTEGER", nullable: false),
                Oreb = table.Column<int>(type: "INTEGER", nullable: false),
                Dreb = table.Column<int>(type: "INTEGER", nullable: false),
                Reb = table.Column<int>(type: "INTEGER", nullable: false),
                Ast = table.Column<int>(type: "INTEGER", nullable: false),
                Tov = table.Column<int>(type: "INTEGER", nullable: false),
                Stl = table.Column<int>(type: "INTEGER", nullable: false),
                Blk = table.Column<int>(type: "INTEGER", nullable: false),
                Pf = table.Column<int>(type: "INTEGER", nullable: false),
                Pts = table.Column<int>(type: "INTEGER", nullable: false),
                PlusMinus = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayerGameLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlayerSeasonStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                PlayerId = table.Column<int>(type: "INTEGER", nullable: false),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                TeamId = table.Column<int>(type: "INTEGER", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                Age = table.Column<double>(type: "REAL", nullable: true),
                GamesPlayed = table.Column<int>(type: "INTEGER", nullable: false),
                Wins = table.Column<int>(type: "INTEGER", nullable: false),
                Losses = table.Column<int>(type: "INTEGER", nullable: false),
                WinPct = table.Column<double>(type: "REAL", nullable: true),
                MinutesPerGame = table.Column<double>(type: "REAL", nullable: false),
                Fgm = table.Column<double>(type: "REAL", nullable: false),
                Fga = table.Column<double>(type: "REAL", nullable: false),
                FgPct = table.Column<double>(type: "REAL", nullable: true),
                Fg3m = table.Column<double>(type: "REAL", nullable: false),
                Fg3a = table.Column<double>(type: "REAL", nullable: false),
                Fg3Pct = table.Column<double>(type: "REAL", nullable: true),
                Ftm = table.Column<double>(type: "REAL", nullable: false),
                Fta = table.Column<double>(type: "REAL", nullable: false),
                FtPct = table.Column<double>(type: "REAL", nullable: true),
                Oreb = table.Column<double>(type: "REAL", nullable: false),
                Dreb = table.Column<double>(type: "REAL", nullable: false),
                Reb = table.Column<double>(type: "REAL", nullable: false),
                Ast = table.Column<double>(type: "REAL", nullable: false),
                Tov = table.Column<double>(type: "REAL", nullable: false),
                Stl = table.Column<double>(type: "REAL", nullable: false),
                Blk = table.Column<double>(type: "REAL", nullable: false),
                Pf = table.Column<double>(type: "REAL", nullable: false),
                Pts = table.Column<double>(type: "REAL", nullable: false),
                PlusMinus = table.Column<double>(type: "REAL", nullable: false),
                DoubleDoubles = table.Column<int>(type: "INTEGER", nullable: false),
                TripleDoubles = table.Column<int>(type: "INTEGER", nullable: false),
                OffRating = table.Column<double>(type: "REAL", nullable: true),
                DefRating = table.Column<double>(type: "REAL", nullable: true),
                NetRating = table.Column<double>(type: "REAL", nullable: true),
                AstPct = table.Column<double>(type: "REAL", nullable: true),
                AstToRatio = table.Column<double>(type: "REAL", nullable: true),
                RebPct = table.Column<double>(type: "REAL", nullable: true),
                EfgPct = table.Column<double>(type: "REAL", nullable: true),
                TsPct = table.Column<double>(type: "REAL", nullable: true),
                UsgPct = table.Column<double>(type: "REAL", nullable: true),
                Pace = table.Column<double>(type: "REAL", nullable: true),
                Pie = table.Column<double>(type: "REAL", nullable: true),
                ClutchGp = table.Column<int>(type: "INTEGER", nullable: true),
                ClutchMin = table.Column<double>(type: "REAL", nullable: true),
                ClutchPts = table.Column<double>(type: "REAL", nullable: true),
                ClutchFgPct = table.Column<double>(type: "REAL", nullable: true),
                ClutchFg3Pct = table.Column<double>(type: "REAL", nullable: true),
                ClutchPlusMinus = table.Column<double>(type: "REAL", nullable: true),
                Height = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                Weight = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                College = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                Country = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                DraftYear = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                DraftRound = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                DraftNumber = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayerSeasonStats", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PlayerGameLogs_GameId_PlayerId",
            table: "PlayerGameLogs",
            columns: new[] { "GameId", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayerGameLogs_Season_GameDate",
            table: "PlayerGameLogs",
            columns: new[] { "Season", "GameDate" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayerGameLogs_Season_PlayerId",
            table: "PlayerGameLogs",
            columns: new[] { "Season", "PlayerId" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayerGameLogs_Season_TeamAbbreviation",
            table: "PlayerGameLogs",
            columns: new[] { "Season", "TeamAbbreviation" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayerSeasonStats_Season_SeasonType_PlayerId",
            table: "PlayerSeasonStats",
            columns: new[] { "Season", "SeasonType", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayerSeasonStats_Season_TeamAbbreviation",
            table: "PlayerSeasonStats",
            columns: new[] { "Season", "TeamAbbreviation" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PlayerGameLogs");

        migrationBuilder.DropTable(
            name: "PlayerSeasonStats");
    }
}
