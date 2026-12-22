using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalClinic.Web.Migrations;

/// <inheritdoc />
public partial class _20261222072322_RequireAndUniquePatientEmailAndPhone : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            migrationBuilder.Sql(@"
DO $$
DECLARE
    missing_email_count integer;
    dup_email_count integer;
    empty_phone_count integer;
    dup_phone_count integer;
BEGIN
    SELECT COUNT(*) INTO missing_email_count
    FROM ""Patient""
    WHERE ""Email"" IS NULL OR btrim(""Email"") = '';

    IF missing_email_count > 0 THEN
        RAISE EXCEPTION 'Migration aborted: % patient row(s) have a missing or empty Email. Populate all patient emails before enforcing Email NOT NULL.', missing_email_count;
    END IF;

    SELECT COUNT(*) INTO dup_email_count
    FROM (
        SELECT lower(btrim(""Email"")) AS norm_email
        FROM ""Patient""
        GROUP BY lower(btrim(""Email""))
        HAVING COUNT(*) > 1
    ) d;

    IF dup_email_count > 0 THEN
        RAISE EXCEPTION 'Migration aborted: % duplicate patient Email group(s) exist (case-insensitive). Resolve duplicate emails before applying this migration.', dup_email_count;
    END IF;

    UPDATE ""Patient""
    SET ""Email"" = lower(btrim(""Email""));

    UPDATE ""Patient""
    SET ""Phone"" = CASE
        WHEN regexp_replace(""Phone"", '[^0-9]', '', 'g') LIKE '0020%'
            THEN '0' || substr(regexp_replace(""Phone"", '[^0-9]', '', 'g'), 5)
        WHEN regexp_replace(""Phone"", '[^0-9]', '', 'g') LIKE '20%'
            THEN '0' || substr(regexp_replace(""Phone"", '[^0-9]', '', 'g'), 3)
        ELSE regexp_replace(""Phone"", '[^0-9]', '', 'g')
    END;

    SELECT COUNT(*) INTO empty_phone_count
    FROM ""Patient""
    WHERE ""Phone"" IS NULL OR ""Phone"" = '';

    IF empty_phone_count > 0 THEN
        RAISE EXCEPTION 'Migration aborted: % patient row(s) have an empty Phone after normalization. Fix phone numbers before applying this migration.', empty_phone_count;
    END IF;

    SELECT COUNT(*) INTO dup_phone_count
    FROM (
        SELECT ""Phone""
        FROM ""Patient""
        GROUP BY ""Phone""
        HAVING COUNT(*) > 1
    ) d;

    IF dup_phone_count > 0 THEN
        RAISE EXCEPTION 'Migration aborted: % duplicate normalized patient Phone group(s) exist. Resolve duplicate phone numbers before enforcing uniqueness.', dup_phone_count;
    END IF;
END $$;
");
        }

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "Patient",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(100)",
            oldMaxLength: 100,
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Patient_Phone",
            table: "Patient",
            column: "Phone",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Patient_Phone",
            table: "Patient");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "Patient",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(100)",
            oldMaxLength: 100);
    }
}
