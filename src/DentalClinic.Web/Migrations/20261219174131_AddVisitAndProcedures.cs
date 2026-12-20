using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DentalClinic.Web.Migrations;

/// <inheritdoc />
public partial class _20261219174131_AddVisitAndProcedures : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Doctor",
            columns: table => new
            {
                DoctorID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserID = table.Column<int>(type: "integer", nullable: false),
                Specialty = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Bio = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                GoogleCalendarId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Doctor", x => x.DoctorID);
                table.ForeignKey(
                    name: "FK_Doctor_User_UserID",
                    column: x => x.UserID,
                    principalTable: "User",
                    principalColumn: "UserID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Appointment",
            columns: table => new
            {
                AppointmentID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PatientID = table.Column<int>(type: "integer", nullable: false),
                DoctorID = table.Column<int>(type: "integer", nullable: false),
                StartTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                EndTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                GoogleEventId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Appointment", x => x.AppointmentID);
                table.CheckConstraint("CK_Appointment_Status", "\"Status\" IN ('Booked','Completed','Cancelled','NoShow')");
                table.ForeignKey(
                    name: "FK_Appointment_Doctor_DoctorID",
                    column: x => x.DoctorID,
                    principalTable: "Doctor",
                    principalColumn: "DoctorID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointment_Patient_PatientID",
                    column: x => x.PatientID,
                    principalTable: "Patient",
                    principalColumn: "PatientID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Visit",
            columns: table => new
            {
                VisitID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PatientID = table.Column<int>(type: "integer", nullable: false),
                DoctorID = table.Column<int>(type: "integer", nullable: false),
                AppointmentID = table.Column<int>(type: "integer", nullable: true),
                VisitType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                VisitDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Diagnosis = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ClinicalNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                FollowUpDate = table.Column<DateOnly>(type: "date", nullable: true),
                FollowUpNotes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Visit", x => x.VisitID);
                table.CheckConstraint("CK_Visit_Status", "\"Status\" IN ('InProgress','Completed','Cancelled')");
                table.CheckConstraint("CK_Visit_Type", "\"VisitType\" IN ('Consultation','Treatment','FollowUp')");
                table.ForeignKey(
                    name: "FK_Visit_Appointment_AppointmentID",
                    column: x => x.AppointmentID,
                    principalTable: "Appointment",
                    principalColumn: "AppointmentID",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Visit_Doctor_DoctorID",
                    column: x => x.DoctorID,
                    principalTable: "Doctor",
                    principalColumn: "DoctorID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Visit_Patient_PatientID",
                    column: x => x.PatientID,
                    principalTable: "Patient",
                    principalColumn: "PatientID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Procedure",
            columns: table => new
            {
                ProcedureID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                VisitID = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                ToothNumber = table.Column<int>(type: "integer", nullable: true),
                Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                PerformedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Procedure", x => x.ProcedureID);
                table.ForeignKey(
                    name: "FK_Procedure_Visit_VisitID",
                    column: x => x.VisitID,
                    principalTable: "Visit",
                    principalColumn: "VisitID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Appointment_DoctorID",
            table: "Appointment",
            column: "DoctorID");

        migrationBuilder.CreateIndex(
            name: "IX_Appointment_PatientID",
            table: "Appointment",
            column: "PatientID");

        migrationBuilder.CreateIndex(
            name: "IX_Doctor_UserID",
            table: "Doctor",
            column: "UserID",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Procedure_VisitID",
            table: "Procedure",
            column: "VisitID");

        migrationBuilder.CreateIndex(
            name: "IX_Visit_AppointmentID",
            table: "Visit",
            column: "AppointmentID");

        migrationBuilder.CreateIndex(
            name: "IX_Visit_DoctorID",
            table: "Visit",
            column: "DoctorID");

        migrationBuilder.CreateIndex(
            name: "IX_Visit_PatientID_VisitDate",
            table: "Visit",
            columns: new[] { "PatientID", "VisitDate" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Procedure");

        migrationBuilder.DropTable(
            name: "Visit");

        migrationBuilder.DropTable(
            name: "Appointment");

        migrationBuilder.DropTable(
            name: "Doctor");
    }
}
