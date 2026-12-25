using Krikbuzz.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Krikbuzz.Api.Data.Migrations;

[DbContext(typeof(MatchDbContext))]
[Migration("20261225145000_AuditChatModeration")]
public sealed class AuditChatModeration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ModerationSource",
            table: "ChatMessages",
            type: "character varying(24)",
            maxLength: 24,
            nullable: false,
            defaultValue: "ai");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ModerationSource",
            table: "ChatMessages");
    }
}
