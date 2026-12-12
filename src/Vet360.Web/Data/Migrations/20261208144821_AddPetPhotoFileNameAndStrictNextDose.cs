using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vet360.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPetPhotoFileNameAndStrictNextDose : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_VaccinationRecords_NextDoseDate",
                table: "VaccinationRecords");

            migrationBuilder.AddColumn<string>(
                name: "PhotoFileName",
                table: "Pets",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_VaccinationRecords_NextDoseDate",
                table: "VaccinationRecords",
                sql: "\"NextDoseDate\" IS NULL OR \"NextDoseDate\" > \"VaccinationDate\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_VaccinationRecords_NextDoseDate",
                table: "VaccinationRecords");

            migrationBuilder.DropColumn(
                name: "PhotoFileName",
                table: "Pets");

            migrationBuilder.AddCheckConstraint(
                name: "CK_VaccinationRecords_NextDoseDate",
                table: "VaccinationRecords",
                sql: "\"NextDoseDate\" IS NULL OR \"NextDoseDate\" >= \"VaccinationDate\"");
        }
    }
}
