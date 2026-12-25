using Krikbuzz.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Krikbuzz.Api.Data.Migrations;

[DbContext(typeof(MatchDbContext))]
[Migration("20261225143000_RemoveCinematicDemoMatch")]
public sealed class RemoveCinematicDemoMatch : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """DELETE FROM "Matches" WHERE "Id" = 'demo-cinematic';""");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            INSERT INTO "Matches" ("Id", "HomeTeam", "AwayTeam", "Status", "CreatedAtUtc")
            SELECT 'demo-cinematic', 'India', 'Australia', 'live', NOW()
            WHERE NOT EXISTS (
                SELECT 1 FROM "Matches" WHERE "Id" = 'demo-cinematic'
            );
            """);
    }
}
