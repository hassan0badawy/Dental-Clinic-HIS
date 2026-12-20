using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DentalClinic.Web.Migrations;

/// <inheritdoc />
public partial class AddContactMessages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ContactMessage",
            columns: table => new
            {
                ContactMessageID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                FullName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Email = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                Subject = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                Message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                IsRead = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContactMessage", x => x.ContactMessageID);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ContactMessage_IsRead_CreatedAt",
            table: "ContactMessage",
            columns: new[] { "IsRead", "CreatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ContactMessage");
    }
}
