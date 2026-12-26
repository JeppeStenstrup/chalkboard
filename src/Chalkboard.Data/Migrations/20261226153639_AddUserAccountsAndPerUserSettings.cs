using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261226153639_AddUserAccountsAndPerUserSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<int>(
            name: "Id",
            table: "UserSettings",
            type: "integer",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer")
            .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);

        migrationBuilder.Sql(
            """SELECT setval(pg_get_serial_sequence('"UserSettings"', 'Id'), COALESCE((SELECT MAX("Id") FROM "UserSettings"), 0) + 1, false);""");

        migrationBuilder.AddColumn<int>(
            name: "UserId",
            table: "UserSettings",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "UserAccounts",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Username = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                NormalizedUsername = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                PasswordHash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "User"),
                CreatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserAccounts", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_UserSettings_UserId",
            table: "UserSettings",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserAccounts_NormalizedUsername",
            table: "UserAccounts",
            column: "NormalizedUsername",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_UserSettings_UserAccounts_UserId",
            table: "UserSettings",
            column: "UserId",
            principalTable: "UserAccounts",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_UserSettings_UserAccounts_UserId",
            table: "UserSettings");

        migrationBuilder.DropTable(
            name: "UserAccounts");

        migrationBuilder.DropIndex(
            name: "IX_UserSettings_UserId",
            table: "UserSettings");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "UserSettings");

        migrationBuilder.AlterColumn<int>(
            name: "Id",
            table: "UserSettings",
            type: "integer",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer")
            .OldAnnotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);
    }
}
