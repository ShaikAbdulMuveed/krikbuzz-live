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
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF to_regclass('public."Balls"') IS NOT NULL THEN
                        ALTER TABLE "Balls"
                            ADD COLUMN IF NOT EXISTS "BowlerName" character varying(100) NOT NULL DEFAULT 'Unrecorded bowler',
                            ADD COLUMN IF NOT EXISTS "CompletedRuns" integer NOT NULL DEFAULT 0,
                            ADD COLUMN IF NOT EXISTS "DismissalType" character varying(24),
                            ADD COLUMN IF NOT EXISTS "DismissedBatterName" character varying(100),
                            ADD COLUMN IF NOT EXISTS "IsFreeHit" boolean NOT NULL DEFAULT FALSE;

                UPDATE "Balls"
                        SET "CompletedRuns" = CASE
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
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF to_regclass('public."Balls"') IS NOT NULL THEN
                        ALTER TABLE "Balls"
                            DROP COLUMN IF EXISTS "BowlerName",
                            DROP COLUMN IF EXISTS "CompletedRuns",
                            DROP COLUMN IF EXISTS "DismissalType",
                            DROP COLUMN IF EXISTS "DismissedBatterName",
                            DROP COLUMN IF EXISTS "IsFreeHit";
                    END IF;
                END $$;
                """);
        }
    }
}
