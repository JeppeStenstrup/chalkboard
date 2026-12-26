using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261226170522_AddPerUserStudyAndFeatureFlags : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DELETE FROM "PlayMasteries";""");

        migrationBuilder.DropPrimaryKey(
            name: "PK_PlayMasteries",
            table: "PlayMasteries");

        migrationBuilder.AddColumn<int>(
            name: "UserId",
            table: "QuizAttempts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "UserId",
            table: "PossessionTags",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Id",
            table: "PlayMasteries",
            type: "integer",
            nullable: false,
            defaultValue: 0)
            .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);

        migrationBuilder.AddColumn<int>(
            name: "UserId",
            table: "PlayMasteries",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddPrimaryKey(
            name: "PK_PlayMasteries",
            table: "PlayMasteries",
            column: "Id");

        migrationBuilder.CreateTable(
            name: "FeatureFlags",
            columns: table => new
            {
                Key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                UpdatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedByUsername = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeatureFlags", x => x.Key);
            });

        migrationBuilder.CreateIndex(
            name: "IX_QuizAttempts_UserId_PlayDefinitionId_AttemptedUtc",
            table: "QuizAttempts",
            columns: new[] { "UserId", "PlayDefinitionId", "AttemptedUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_PossessionTags_UserId_GameId_ActionNumber",
            table: "PossessionTags",
            columns: new[] { "UserId", "GameId", "ActionNumber" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayMasteries_PlayDefinitionId",
            table: "PlayMasteries",
            column: "PlayDefinitionId");

        migrationBuilder.CreateIndex(
            name: "IX_PlayMasteries_UserId_NextReviewUtc",
            table: "PlayMasteries",
            columns: new[] { "UserId", "NextReviewUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayMasteries_UserId_PlayDefinitionId",
            table: "PlayMasteries",
            columns: new[] { "UserId", "PlayDefinitionId" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_PlayMasteries_UserAccounts_UserId",
            table: "PlayMasteries",
            column: "UserId",
            principalTable: "UserAccounts",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_PossessionTags_UserAccounts_UserId",
            table: "PossessionTags",
            column: "UserId",
            principalTable: "UserAccounts",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_QuizAttempts_UserAccounts_UserId",
            table: "QuizAttempts",
            column: "UserId",
            principalTable: "UserAccounts",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_PlayMasteries_UserAccounts_UserId",
            table: "PlayMasteries");

        migrationBuilder.DropForeignKey(
            name: "FK_PossessionTags_UserAccounts_UserId",
            table: "PossessionTags");

        migrationBuilder.DropForeignKey(
            name: "FK_QuizAttempts_UserAccounts_UserId",
            table: "QuizAttempts");

        migrationBuilder.DropTable(
            name: "FeatureFlags");

        migrationBuilder.DropIndex(
            name: "IX_QuizAttempts_UserId_PlayDefinitionId_AttemptedUtc",
            table: "QuizAttempts");

        migrationBuilder.DropIndex(
            name: "IX_PossessionTags_UserId_GameId_ActionNumber",
            table: "PossessionTags");

        migrationBuilder.DropPrimaryKey(
            name: "PK_PlayMasteries",
            table: "PlayMasteries");

        migrationBuilder.DropIndex(
            name: "IX_PlayMasteries_PlayDefinitionId",
            table: "PlayMasteries");

        migrationBuilder.DropIndex(
            name: "IX_PlayMasteries_UserId_NextReviewUtc",
            table: "PlayMasteries");

        migrationBuilder.DropIndex(
            name: "IX_PlayMasteries_UserId_PlayDefinitionId",
            table: "PlayMasteries");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "QuizAttempts");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "PossessionTags");

        migrationBuilder.DropColumn(
            name: "Id",
            table: "PlayMasteries");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "PlayMasteries");

        migrationBuilder.AddPrimaryKey(
            name: "PK_PlayMasteries",
            table: "PlayMasteries",
            column: "PlayDefinitionId");
    }
}
