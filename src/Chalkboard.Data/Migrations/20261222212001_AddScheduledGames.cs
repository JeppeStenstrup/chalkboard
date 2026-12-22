using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261222212001_AddScheduledGames : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ScheduledGames",
            columns: table => new
            {
                GameId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                GameDate = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                GameTimeUtc = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                GameStatus = table.Column<int>(type: "INTEGER", nullable: false),
                StatusText = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                HomeTeamId = table.Column<int>(type: "INTEGER", nullable: true),
                HomeTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                AwayTeamId = table.Column<int>(type: "INTEGER", nullable: true),
                AwayTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                ArenaName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                ArenaCity = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                Broadcaster = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScheduledGames", x => x.GameId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledGames_Season_GameStatus_GameDate",
            table: "ScheduledGames",
            columns: new[] { "Season", "GameStatus", "GameDate" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ScheduledGames");
    }
}
