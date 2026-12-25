using Krikbuzz.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Krikbuzz.Api.Data.Migrations;

[DbContext(typeof(MatchDbContext))]
[Migration("20261225135000_AddFanPulseVotes")]
public sealed class AddFanPulseVotes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "FanPulseVotes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MatchId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                PollId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Option = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FanPulseVotes", vote => vote.Id);
                table.ForeignKey(
                    name: "FK_FanPulseVotes_Matches_MatchId",
                    column: vote => vote.MatchId,
                    principalTable: "Matches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_FanPulseVotes_Users_UserId",
                    column: vote => vote.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_FanPulseVotes_MatchId_PollId",
            table: "FanPulseVotes",
            columns: new[] { "MatchId", "PollId" });
        migrationBuilder.CreateIndex(
            name: "IX_FanPulseVotes_PollId_UserId",
            table: "FanPulseVotes",
            columns: new[] { "PollId", "UserId" },
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_FanPulseVotes_UserId",
            table: "FanPulseVotes",
            column: "UserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "FanPulseVotes");
    }
}
