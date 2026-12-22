using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalClinic.Web.Migrations;

/// <inheritdoc />
public partial class _20261220215957_RealAppointmentScheduling : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Appointment_DoctorID",
            table: "Appointment");

        migrationBuilder.DropIndex(
            name: "IX_Appointment_PatientID",
            table: "Appointment");

        migrationBuilder.AddColumn<string>(
            name: "CalendarSyncError",
            table: "Appointment",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CalendarSyncStatus",
            table: "Appointment",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "NotSynced");

        migrationBuilder.AddColumn<string>(
            name: "Notes",
            table: "Appointment",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Appointment_DoctorID_StartTime",
            table: "Appointment",
            columns: new[] { "DoctorID", "StartTime" });

        migrationBuilder.CreateIndex(
            name: "IX_Appointment_PatientID_StartTime",
            table: "Appointment",
            columns: new[] { "PatientID", "StartTime" });

        migrationBuilder.AddCheckConstraint(
            name: "CK_Appointment_CalendarSyncStatus",
            table: "Appointment",
            sql: "\"CalendarSyncStatus\" IN ('NotSynced','Synced','Failed')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Appointment_DoctorID_StartTime",
            table: "Appointment");

        migrationBuilder.DropIndex(
            name: "IX_Appointment_PatientID_StartTime",
            table: "Appointment");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Appointment_CalendarSyncStatus",
            table: "Appointment");

        migrationBuilder.DropColumn(
            name: "CalendarSyncError",
            table: "Appointment");

        migrationBuilder.DropColumn(
            name: "CalendarSyncStatus",
            table: "Appointment");

        migrationBuilder.DropColumn(
            name: "Notes",
            table: "Appointment");

        migrationBuilder.CreateIndex(
            name: "IX_Appointment_DoctorID",
            table: "Appointment",
            column: "DoctorID");

        migrationBuilder.CreateIndex(
            name: "IX_Appointment_PatientID",
            table: "Appointment",
            column: "PatientID");
    }
}
