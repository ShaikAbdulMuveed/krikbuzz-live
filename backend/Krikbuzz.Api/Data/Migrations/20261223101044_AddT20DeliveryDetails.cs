using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Krikbuzz.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddT20DeliveryDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BowlerName",
                table: "Balls",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "Unrecorded bowler");

            migrationBuilder.AddColumn<int>(
                name: "CompletedRuns",
                table: "Balls",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DismissalType",
                table: "Balls",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DismissedBatterName",
                table: "Balls",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsFreeHit",
                table: "Balls",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE "Balls"
                SET "CompletedRuns" = CASE
                    WHEN "ExtraType" = 'wide' OR "BatterRuns" IN (4, 6) THEN 0
                    ELSE "BatterRuns"
                END;

                UPDATE "Balls"
                SET "DismissedBatterName" = "BatterName"
                WHERE "Wicket" = TRUE;

                UPDATE "Balls" AS current_ball
                SET "IsFreeHit" = COALESCE((
                    SELECT latest."ExtraType" = 'noBall'
                    FROM "Balls" AS latest
                    WHERE latest."MatchId" = current_ball."MatchId"
                        AND latest."Innings" = current_ball."Innings"
                        AND latest."Seq" < current_ball."Seq"
                        AND (latest."ExtraType" = 'noBall' OR latest."LegalDelivery" = TRUE)
                    ORDER BY latest."Seq" DESC
                    LIMIT 1
                ), FALSE);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BowlerName",
                table: "Balls");

            migrationBuilder.DropColumn(
                name: "CompletedRuns",
                table: "Balls");

            migrationBuilder.DropColumn(
                name: "DismissalType",
                table: "Balls");

            migrationBuilder.DropColumn(
                name: "DismissedBatterName",
                table: "Balls");

            migrationBuilder.DropColumn(
                name: "IsFreeHit",
                table: "Balls");
        }
    }
}
