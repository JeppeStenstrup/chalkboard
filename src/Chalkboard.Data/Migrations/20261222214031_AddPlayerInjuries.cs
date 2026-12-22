using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261222214031_AddPlayerInjuries : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PlayerInjuries",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                InjuryId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Season = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                TeamName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                PlayerName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Position = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                InjuryType = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                ReturnDate = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                ShortComment = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                UpdatedUtc = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                IngestedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayerInjuries", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PlayerInjuries_InjuryId",
            table: "PlayerInjuries",
            column: "InjuryId");

        migrationBuilder.CreateIndex(
            name: "IX_PlayerInjuries_Season_TeamAbbreviation",
            table: "PlayerInjuries",
            columns: new[] { "Season", "TeamAbbreviation" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PlayerInjuries");
    }
}
