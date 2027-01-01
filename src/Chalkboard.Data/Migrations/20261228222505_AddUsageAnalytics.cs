using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261228222505_AddUsageAnalytics : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "UsageDailyRollups",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DayUtc = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                DimensionType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                DimensionKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                DimensionLabel = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                EventCount = table.Column<int>(type: "integer", nullable: false),
                UniqueVisitors = table.Column<int>(type: "integer", nullable: false),
                ReturningVisitors = table.Column<int>(type: "integer", nullable: false),
                SocialUnfurls = table.Column<int>(type: "integer", nullable: false),
                UpdatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UsageDailyRollups", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UsageEvents",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                OccurredUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                DayUtc = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                EventType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                TrafficClass = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Sport = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                RouteTemplate = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                TargetKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                TargetLabel = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                ReferrerHost = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                VisitorHash = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                IsReturning = table.Column<bool>(type: "boolean", nullable: false),
                UserAgentFamily = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UsageEvents", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_UsageDailyRollups_DayUtc_DimensionType_DimensionKey",
            table: "UsageDailyRollups",
            columns: new[] { "DayUtc", "DimensionType", "DimensionKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UsageDailyRollups_DimensionType_DayUtc",
            table: "UsageDailyRollups",
            columns: new[] { "DimensionType", "DayUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_UsageEvents_DayUtc",
            table: "UsageEvents",
            column: "DayUtc");

        migrationBuilder.CreateIndex(
            name: "IX_UsageEvents_EventType_OccurredUtc",
            table: "UsageEvents",
            columns: new[] { "EventType", "OccurredUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_UsageEvents_TrafficClass_OccurredUtc",
            table: "UsageEvents",
            columns: new[] { "TrafficClass", "OccurredUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "UsageDailyRollups");

        migrationBuilder.DropTable(
            name: "UsageEvents");
    }
}
