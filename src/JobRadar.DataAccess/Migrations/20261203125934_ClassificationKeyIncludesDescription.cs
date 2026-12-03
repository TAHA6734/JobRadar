using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobRadar.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class ClassificationKeyIncludesDescription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_JobClassifications_JobId_Model_PromptVersion",
                table: "JobClassifications");

            migrationBuilder.CreateIndex(
                name: "IX_JobClassifications_JobId_Model_PromptVersion_InputHadDescription",
                table: "JobClassifications",
                columns: new[] { "JobId", "Model", "PromptVersion", "InputHadDescription" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_JobClassifications_JobId_Model_PromptVersion_InputHadDescription",
                table: "JobClassifications");

            migrationBuilder.CreateIndex(
                name: "IX_JobClassifications_JobId_Model_PromptVersion",
                table: "JobClassifications",
                columns: new[] { "JobId", "Model", "PromptVersion" },
                unique: true);
        }
    }
}
