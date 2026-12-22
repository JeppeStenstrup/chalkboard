using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261222202754_AddUserSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "UserSettings",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                FavoriteTeamAbbreviation = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                FavoritePlayerIdsJson = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                UpdatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserSettings", x => x.Id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "UserSettings");
    }
}
