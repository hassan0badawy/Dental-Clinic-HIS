using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalClinic.Web.Migrations;

/// <inheritdoc />
public partial class AddVisitAmendments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AmendmentReason",
            table: "Visit",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "PreviousVisitID",
            table: "Visit",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Version",
            table: "Visit",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.CreateIndex(
            name: "IX_Visit_PreviousVisitID",
            table: "Visit",
            column: "PreviousVisitID",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Visit_Visit_PreviousVisitID",
            table: "Visit",
            column: "PreviousVisitID",
            principalTable: "Visit",
            principalColumn: "VisitID",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Visit_Visit_PreviousVisitID",
            table: "Visit");

        migrationBuilder.DropIndex(
            name: "IX_Visit_PreviousVisitID",
            table: "Visit");

        migrationBuilder.DropColumn(
            name: "AmendmentReason",
            table: "Visit");

        migrationBuilder.DropColumn(
            name: "PreviousVisitID",
            table: "Visit");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "Visit");
    }
}
