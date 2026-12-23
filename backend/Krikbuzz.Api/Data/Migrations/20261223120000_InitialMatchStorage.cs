using Krikbuzz.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Krikbuzz.Api.Data.Migrations;

[DbContext(typeof(MatchDbContext))]
[Migration("20261223120000_InitialMatchStorage")]
public sealed class InitialMatchStorage : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Matches",
            columns: table => new
            {
                Id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                HomeTeam = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                AwayTeam = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_Matches", match => match.Id));

        migrationBuilder.CreateTable(
            name: "Balls",
            columns: table => new
            {
                MatchId = table.Column<string>(type: "character varying(64)", nullable: false),
                Seq = table.Column<int>(type: "integer", nullable: false),
                Innings = table.Column<int>(type: "integer", nullable: false),
                Over = table.Column<int>(type: "integer", nullable: false),
                BallInOver = table.Column<int>(type: "integer", nullable: false),
                DeliveryInOver = table.Column<int>(type: "integer", nullable: false),
                BatterRuns = table.Column<int>(type: "integer", nullable: false),
                Extras = table.Column<int>(type: "integer", nullable: false),
                ExtraType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                Wicket = table.Column<bool>(type: "boolean", nullable: false),
                LegalDelivery = table.Column<bool>(type: "boolean", nullable: false),
                Commentary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                DeliveredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Balls", ball => new { ball.MatchId, ball.Seq });
                table.ForeignKey(
                    name: "FK_Balls_Matches_MatchId",
                    column: ball => ball.MatchId,
                    principalTable: "Matches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Balls_MatchId_Innings_Over_Seq",
            table: "Balls",
            columns: new[] { "MatchId", "Innings", "Over", "Seq" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "Balls");
        migrationBuilder.DropTable(name: "Matches");
    }
}
