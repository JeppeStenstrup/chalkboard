using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20270102151548_AddM29ScheduledJobsAndPrecomputedAnalytics : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PrecomputedAnalytics",
            columns: table => new
            {
                CacheKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SourceCount = table.Column<int>(type: "integer", nullable: false),
                PayloadJson = table.Column<string>(type: "text", nullable: false),
                ComputedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PrecomputedAnalytics", x => x.CacheKey);
            });

        migrationBuilder.CreateTable(
            name: "ScheduledJobConfigs",
            columns: table => new
            {
                Key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                UpdatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedBy = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScheduledJobConfigs", x => x.Key);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PrecomputedAnalytics_Category_Season",
            table: "PrecomputedAnalytics",
            columns: new[] { "Category", "Season" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PrecomputedAnalytics");

        migrationBuilder.DropTable(
            name: "ScheduledJobConfigs");
    }
}
