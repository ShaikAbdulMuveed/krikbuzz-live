using Krikbuzz.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Krikbuzz.Api.Data.Migrations;

[DbContext(typeof(MatchDbContext))]
[Migration("20261223140000_AddPredictions")]
public sealed class AddPredictions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Predictions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MatchId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Innings = table.Column<int>(type: "integer", nullable: false),
                Over = table.Column<int>(type: "integer", nullable: false),
                Bucket = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                ActualRuns = table.Column<int>(type: "integer", nullable: true),
                PointsScored = table.Column<int>(type: "integer", nullable: true),
                ScoredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Predictions", prediction => prediction.Id);
                table.ForeignKey(
                    name: "FK_Predictions_Matches_MatchId",
                    column: prediction => prediction.MatchId,
                    principalTable: "Matches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Predictions_Users_UserId",
                    column: prediction => prediction.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Predictions_MatchId_Innings_Over",
            table: "Predictions",
            columns: new[] { "MatchId", "Innings", "Over" });

        migrationBuilder.CreateIndex(
            name: "IX_Predictions_MatchId_UserId_Innings_Over",
            table: "Predictions",
            columns: new[] { "MatchId", "UserId", "Innings", "Over" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "Predictions");
    }
}
