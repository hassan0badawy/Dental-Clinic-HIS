using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalClinic.Web.Migrations;

// Adds Visit.VisitSource (Scheduled / WalkIn) and allows only one visit per appointment.
// If an existing database already has two visits for one appointment, creating the unique index fails.
// Find them with:
//   SELECT "AppointmentID", COUNT(*) FROM "Visit"
//   WHERE "AppointmentID" IS NOT NULL AND "PreviousVisitID" IS NULL AND "Status" <> 'Cancelled'
//   GROUP BY "AppointmentID" HAVING COUNT(*) > 1;
public partial class _20261221120000_AddVisitSource : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_Visit_Appointment_AppointmentID", table: "Visit");
        migrationBuilder.DropIndex(name: "IX_Visit_AppointmentID", table: "Visit");

        migrationBuilder.AddColumn<string>(
            name: "VisitSource",
            table: "Visit",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "WalkIn");

        // Existing visits: linked to an appointment => Scheduled. Then remove the temporary default.
        migrationBuilder.Sql(@"UPDATE ""Visit"" SET ""VisitSource"" = 'Scheduled' WHERE ""AppointmentID"" IS NOT NULL;");
        migrationBuilder.Sql(@"ALTER TABLE ""Visit"" ALTER COLUMN ""VisitSource"" DROP DEFAULT;");

        migrationBuilder.CreateIndex(
            name: "IX_Visit_AppointmentID",
            table: "Visit",
            column: "AppointmentID",
            unique: true,
            filter: "\"AppointmentID\" IS NOT NULL AND \"PreviousVisitID\" IS NULL AND \"Status\" <> 'Cancelled'");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Visit_Source",
            table: "Visit",
            sql: "\"VisitSource\" IN ('Scheduled','WalkIn')");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Visit_SourceAppointment",
            table: "Visit",
            sql: "(\"VisitSource\" = 'Scheduled' AND \"AppointmentID\" IS NOT NULL) OR (\"VisitSource\" = 'WalkIn' AND \"AppointmentID\" IS NULL)");

        migrationBuilder.AddForeignKey(
            name: "FK_Visit_Appointment_AppointmentID",
            table: "Visit",
            column: "AppointmentID",
            principalTable: "Appointment",
            principalColumn: "AppointmentID");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_Visit_Appointment_AppointmentID", table: "Visit");
        migrationBuilder.DropCheckConstraint(name: "CK_Visit_SourceAppointment", table: "Visit");
        migrationBuilder.DropCheckConstraint(name: "CK_Visit_Source", table: "Visit");
        migrationBuilder.DropIndex(name: "IX_Visit_AppointmentID", table: "Visit");
        migrationBuilder.DropColumn(name: "VisitSource", table: "Visit");

        migrationBuilder.CreateIndex(name: "IX_Visit_AppointmentID", table: "Visit", column: "AppointmentID");

        migrationBuilder.AddForeignKey(
            name: "FK_Visit_Appointment_AppointmentID",
            table: "Visit",
            column: "AppointmentID",
            principalTable: "Appointment",
            principalColumn: "AppointmentID",
            onDelete: ReferentialAction.SetNull);
    }
}
