using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261223200454_AddPlayerPassingStats : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PlayerPassingStats",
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
                GamesPlayed = table.Column<int>(type: "INTEGER", nullable: false),
                PassesMade = table.Column<double>(type: "REAL", nullable: true),
                PassesReceived = table.Column<double>(type: "REAL", nullable: true),
                Ast = table.Column<double>(type: "REAL", nullable: true),
                SecondaryAst = table.Column<double>(type: "REAL", nullable: true),
                PotentialAst = table.Column<double>(type: "REAL", nullable: true),
                AstPointsCreated = table.Column<double>(type: "REAL", nullable: true),
                AstAdj = table.Column<double>(type: "REAL", nullable: true),
                AstToPassPct = table.Column<double>(type: "REAL", nullable: true),
                AstToPassPctAdj = table.Column<double>(type: "REAL", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayerPassingStats", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PlayerPassingStats_Season_SeasonType_PlayerId",
            table: "PlayerPassingStats",
            columns: new[] { "Season", "SeasonType", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayerPassingStats_Season_TeamAbbreviation",
            table: "PlayerPassingStats",
            columns: new[] { "Season", "TeamAbbreviation" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PlayerPassingStats");
    }
}
