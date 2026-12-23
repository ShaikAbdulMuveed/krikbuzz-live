using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Krikbuzz.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CompleteSimulatorColumnSet : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF to_regclass('public."Balls"') IS NOT NULL THEN
                        ALTER TABLE "Balls"
                            ADD COLUMN IF NOT EXISTS "AwayTeam" character varying(100) NOT NULL DEFAULT '',
                            ADD COLUMN IF NOT EXISTS "BowlerName" character varying(100) NOT NULL DEFAULT 'Unrecorded bowler',
                            ADD COLUMN IF NOT EXISTS "CompletedRuns" integer NOT NULL DEFAULT 0,
                            ADD COLUMN IF NOT EXISTS "DismissalType" character varying(24),
                            ADD COLUMN IF NOT EXISTS "DismissedBatterName" character varying(100),
                            ADD COLUMN IF NOT EXISTS "HomeTeam" character varying(100) NOT NULL DEFAULT '',
                            ADD COLUMN IF NOT EXISTS "IsFreeHit" boolean NOT NULL DEFAULT FALSE;

                        UPDATE "Balls"
                        SET "CompletedRuns" = CASE
                            WHEN "ExtraType" IN ('bye', 'legBye') THEN "Extras"
                            WHEN "ExtraType" = 'wide' OR "BatterRuns" IN (4, 6) THEN 0
                            ELSE "BatterRuns"
                        END
                        WHERE "CompletedRuns" = 0;

                        UPDATE "Balls"
                        SET "DismissedBatterName" = "BatterName"
                        WHERE "Wicket" = TRUE AND "DismissedBatterName" IS NULL;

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

                        IF to_regclass('public."Matches"') IS NOT NULL THEN
                            UPDATE "Balls" AS ball
                            SET "HomeTeam" = match."HomeTeam",
                                "AwayTeam" = match."AwayTeam"
                            FROM "Matches" AS match
                            WHERE ball."MatchId" = match."Id"
                                AND (ball."HomeTeam" = '' OR ball."AwayTeam" = '');
                        END IF;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The columns are also managed by earlier migrations on databases with existing history.
        }
    }
}
