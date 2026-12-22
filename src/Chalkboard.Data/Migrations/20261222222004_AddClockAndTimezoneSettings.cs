using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261222222004_AddClockAndTimezoneSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "TimeZoneId",
            table: "UserSettings",
            type: "TEXT",
            maxLength: 64,
            nullable: false,
            defaultValue: "America/New_York");

        migrationBuilder.AddColumn<bool>(
            name: "Use24HourClock",
            table: "UserSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TimeZoneId",
            table: "UserSettings");

        migrationBuilder.DropColumn(
            name: "Use24HourClock",
            table: "UserSettings");
    }
}
