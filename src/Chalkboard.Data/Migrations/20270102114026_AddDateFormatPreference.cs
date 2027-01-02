using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20270102114026_AddDateFormatPreference : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DateFormat",
            table: "UserSettings",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "ymd");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DateFormat",
            table: "UserSettings");
    }
}
