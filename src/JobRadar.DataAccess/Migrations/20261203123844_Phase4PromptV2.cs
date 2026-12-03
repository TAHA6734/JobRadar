using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobRadar.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class Phase4PromptV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HumanIsSoftwareRole",
                table: "JobPostings",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Confidence",
                table: "JobClassifications",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSoftwareRole",
                table: "JobClassifications",
                type: "bit",
                nullable: true);

            // Existing labels with a real tech category were software roles.
            migrationBuilder.Sql(
                "UPDATE JobPostings SET HumanIsSoftwareRole = 1 WHERE HumanCategory IS NOT NULL AND HumanCategory <> 'Other'");
            // "Other" mixed several kinds of postings and no longer exists: the job goes back to the labeling queue
            // (HumanIsNewGradFriendly is kept so the earlier answer is prefilled).
            migrationBuilder.Sql(
                "UPDATE JobPostings SET HumanCategory = NULL, LabeledAt = NULL WHERE HumanCategory = 'Other'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HumanIsSoftwareRole",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "Confidence",
                table: "JobClassifications");

            migrationBuilder.DropColumn(
                name: "IsSoftwareRole",
                table: "JobClassifications");
        }
    }
}
