using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Krikbuzz.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPredictionMarkets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Predictions_MatchId_Innings_Over",
                table: "Predictions");

            migrationBuilder.DropIndex(
                name: "IX_Predictions_MatchId_UserId_Innings_Over",
                table: "Predictions");

            migrationBuilder.AddColumn<string>(
                name: "Market",
                table: "Predictions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "next-over");

            migrationBuilder.AddColumn<string>(
                name: "Result",
                table: "Predictions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Selection",
                table: "Predictions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Predictions_MatchId_Market_Innings_Over",
                table: "Predictions",
                columns: new[] { "MatchId", "Market", "Innings", "Over" });

            migrationBuilder.CreateIndex(
                name: "IX_Predictions_MatchId_UserId_Market_Innings_Over",
                table: "Predictions",
                columns: new[] { "MatchId", "UserId", "Market", "Innings", "Over" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Predictions_MatchId_Market_Innings_Over",
                table: "Predictions");

            migrationBuilder.DropIndex(
                name: "IX_Predictions_MatchId_UserId_Market_Innings_Over",
                table: "Predictions");

            migrationBuilder.DropColumn(
                name: "Market",
                table: "Predictions");

            migrationBuilder.DropColumn(
                name: "Result",
                table: "Predictions");

            migrationBuilder.DropColumn(
                name: "Selection",
                table: "Predictions");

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
    }
}
