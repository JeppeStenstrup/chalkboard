using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20270102145434_AddBackgroundJobsQueue : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BackgroundJobs",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                JobType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Lane = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Scope = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Label = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                PayloadJson = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                Phase = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                ProgressCurrent = table.Column<int>(type: "integer", nullable: true),
                ProgressTotal = table.Column<int>(type: "integer", nullable: true),
                ProgressDetail = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                LogTail = table.Column<string>(type: "character varying(12000)", maxLength: 12000, nullable: true),
                RequestedBy = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                RequestedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                StartedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                FinishedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                HeartbeatUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                WorkerInstance = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                CancelRequested = table.Column<bool>(type: "boolean", nullable: false),
                ErrorMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                ResultSummary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ScraperRunId = table.Column<long>(type: "bigint", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BackgroundJobs", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BackgroundJobs_RequestedUtc",
            table: "BackgroundJobs",
            column: "RequestedUtc");

        migrationBuilder.CreateIndex(
            name: "IX_BackgroundJobs_Scope_Status",
            table: "BackgroundJobs",
            columns: new[] { "Scope", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_BackgroundJobs_Status_Lane_RequestedUtc",
            table: "BackgroundJobs",
            columns: new[] { "Status", "Lane", "RequestedUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BackgroundJobs");
    }
}
