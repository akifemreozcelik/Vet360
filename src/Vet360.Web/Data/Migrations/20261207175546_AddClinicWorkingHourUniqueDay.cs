using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vet360.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddClinicWorkingHourUniqueDay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ClinicWorkingHours_ClinicId",
                table: "ClinicWorkingHours");

            migrationBuilder.CreateIndex(
                name: "UX_ClinicWorkingHours_ClinicId_DayOfWeek",
                table: "ClinicWorkingHours",
                columns: new[] { "ClinicId", "DayOfWeek" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_ClinicWorkingHours_ClinicId_DayOfWeek",
                table: "ClinicWorkingHours");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicWorkingHours_ClinicId",
                table: "ClinicWorkingHours",
                column: "ClinicId");
        }
    }
}
