using Krikbuzz.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Krikbuzz.Api.Data.Migrations;

[DbContext(typeof(MatchDbContext))]
[Migration("20261225115000_AddUniqueDisplayNames")]
public sealed class AddUniqueDisplayNames : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "NormalizedName",
            table: "Users",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: string.Empty);

        migrationBuilder.Sql(
            """
            WITH ranked AS (
                SELECT "Id",
                       UPPER(BTRIM("Name")) AS base_name,
                       ROW_NUMBER() OVER (
                           PARTITION BY UPPER(BTRIM("Name"))
                           ORDER BY "CreatedAtUtc", "Id") AS duplicate_number
                FROM "Users"
            )
            UPDATE "Users" AS users
            SET "NormalizedName" =
                CASE
                    WHEN ranked.duplicate_number = 1 THEN ranked.base_name
                    ELSE LEFT(ranked.base_name, 87) || '-' ||
                         LEFT(REPLACE(users."Id"::text, '-', ''), 12)
                END,
                "Name" =
                CASE
                    WHEN ranked.duplicate_number = 1 THEN users."Name"
                    ELSE LEFT(BTRIM(users."Name"), 87) || '-' ||
                         LEFT(REPLACE(users."Id"::text, '-', ''), 12)
                END
            FROM ranked
            WHERE users."Id" = ranked."Id";
            """);

        migrationBuilder.CreateIndex(
            name: "IX_Users_NormalizedName",
            table: "Users",
            column: "NormalizedName",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Users_NormalizedName",
            table: "Users");
        migrationBuilder.DropColumn(
            name: "NormalizedName",
            table: "Users");
    }
}
