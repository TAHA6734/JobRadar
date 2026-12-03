using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobRadar.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class Phase5OverrideAndLabels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FilterOverride",
                table: "JobPostings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FilterOverrideNote",
                table: "JobPostings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HumanCategory",
                table: "JobPostings",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HumanIsNewGradFriendly",
                table: "JobPostings",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LabeledAt",
                table: "JobPostings",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FilterOverride",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "FilterOverrideNote",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "HumanCategory",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "HumanIsNewGradFriendly",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "LabeledAt",
                table: "JobPostings");
        }
    }
}
