using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobRadar.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class Phase4Classification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Category",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "FitScore",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "IsNewGradFriendly",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "Reasoning",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "Summary",
                table: "JobPostings");

            migrationBuilder.CreateTable(
                name: "JobClassifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobId = table.Column<int>(type: "int", nullable: false),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PromptVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsNewGradFriendly = table.Column<bool>(type: "bit", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FitScore = table.Column<int>(type: "int", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Reasoning = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TechStack = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    InputHadDescription = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobClassifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobClassifications_JobPostings_JobId",
                        column: x => x.JobId,
                        principalTable: "JobPostings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LlmCalls",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobId = table.Column<int>(type: "int", nullable: false),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PromptVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    InputTokens = table.Column<int>(type: "int", nullable: false),
                    OutputTokens = table.Column<int>(type: "int", nullable: false),
                    EstimatedCostUsd = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: false),
                    LatencyMs = table.Column<int>(type: "int", nullable: false),
                    Success = table.Column<bool>(type: "bit", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmCalls", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JobClassifications_JobId_Model_PromptVersion",
                table: "JobClassifications",
                columns: new[] { "JobId", "Model", "PromptVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LlmCalls_CreatedAt",
                table: "LlmCalls",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LlmCalls_JobId_Model_PromptVersion",
                table: "LlmCalls",
                columns: new[] { "JobId", "Model", "PromptVersion" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JobClassifications");

            migrationBuilder.DropTable(
                name: "LlmCalls");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "JobPostings",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FitScore",
                table: "JobPostings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsNewGradFriendly",
                table: "JobPostings",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Reasoning",
                table: "JobPostings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                table: "JobPostings",
                type: "nvarchar(max)",
                nullable: true);
        }
    }
}
