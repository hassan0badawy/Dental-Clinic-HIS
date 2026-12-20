using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalClinic.Web.Migrations;

/// <inheritdoc />
public partial class _20261220031807_ReconcileDoctorProfileForP1 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Doctor_User_UserID",
            table: "Doctor");

        migrationBuilder.RenameColumn(
            name: "GoogleCalendarId",
            table: "Doctor",
            newName: "CalendarId");

        migrationBuilder.Sql(
            "UPDATE \"Doctor\" SET \"Specialty\" = 'Not specified' WHERE \"Specialty\" IS NULL;");

        migrationBuilder.AlterColumn<string>(
            name: "Specialty",
            table: "Doctor",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(100)",
            oldMaxLength: 100,
            oldNullable: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Doctor_User_UserID",
            table: "Doctor",
            column: "UserID",
            principalTable: "User",
            principalColumn: "UserID",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Doctor_User_UserID",
            table: "Doctor");

        migrationBuilder.RenameColumn(
            name: "CalendarId",
            table: "Doctor",
            newName: "GoogleCalendarId");

        migrationBuilder.AlterColumn<string>(
            name: "Specialty",
            table: "Doctor",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(100)",
            oldMaxLength: 100);

        migrationBuilder.AddForeignKey(
            name: "FK_Doctor_User_UserID",
            table: "Doctor",
            column: "UserID",
            principalTable: "User",
            principalColumn: "UserID",
            onDelete: ReferentialAction.Cascade);
    }
}
