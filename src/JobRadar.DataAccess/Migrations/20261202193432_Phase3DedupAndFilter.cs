using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobRadar.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class Phase3DedupAndFilter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CanonicalKey",
                table: "JobPostings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FilterReason",
                table: "JobPostings",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FilterStatus",
                table: "JobPostings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pending");

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "JobPostings",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<bool>(
                name: "IsInternship",
                table: "JobPostings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastSeenAt",
                table: "JobPostings",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "SeenInSources",
                table: "JobPostings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            // Existing rows: first/last seen = when collected; the only known source is their own.
            // CanonicalKey stays NULL until `reprocess` (computed in C#, in one place).
            migrationBuilder.Sql("UPDATE JobPostings SET FirstSeenAt = CollectedAt, LastSeenAt = CollectedAt, SeenInSources = Source");

            migrationBuilder.CreateIndex(
                name: "IX_JobPostings_CanonicalKey",
                table: "JobPostings",
                column: "CanonicalKey",
                unique: true,
                filter: "[CanonicalKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_JobPostings_CanonicalKey",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "CanonicalKey",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "FilterReason",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "FilterStatus",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "IsInternship",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "LastSeenAt",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "SeenInSources",
                table: "JobPostings");
        }
    }
}
