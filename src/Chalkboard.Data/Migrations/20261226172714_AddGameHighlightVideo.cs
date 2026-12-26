using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261226172714_AddGameHighlightVideo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "HighlightVideoTitle",
            table: "Games",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HighlightVideoUrl",
            table: "Games",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "HighlightVideoTitle",
            table: "Games");

        migrationBuilder.DropColumn(
            name: "HighlightVideoUrl",
            table: "Games");
    }
}
