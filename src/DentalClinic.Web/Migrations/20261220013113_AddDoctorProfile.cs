using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DentalClinic.Web.Migrations;

/// <inheritdoc />
public partial class _20261220013113_AddDoctorProfile : Migration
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
                Specialty = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Bio = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                CalendarId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Doctor", x => x.DoctorID);
                table.ForeignKey(
                    name: "FK_Doctor_User_UserID",
                    column: x => x.UserID,
                    principalTable: "User",
                    principalColumn: "UserID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Doctor_UserID",
            table: "Doctor",
            column: "UserID",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Doctor");
    }
}
