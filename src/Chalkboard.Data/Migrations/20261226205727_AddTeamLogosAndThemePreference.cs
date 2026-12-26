using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261226205727_AddTeamLogosAndThemePreference : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Theme",
            table: "UserSettings",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "dark");

        migrationBuilder.AddColumn<string>(
            name: "LogoUrl",
            table: "Teams",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "LogoDarkUrl",
            table: "NhlTeams",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "LogoUrl",
            table: "NhlTeams",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Theme",
            table: "UserSettings");

        migrationBuilder.DropColumn(
            name: "LogoUrl",
            table: "Teams");

        migrationBuilder.DropColumn(
            name: "LogoDarkUrl",
            table: "NhlTeams");

        migrationBuilder.DropColumn(
            name: "LogoUrl",
            table: "NhlTeams");
    }
}
