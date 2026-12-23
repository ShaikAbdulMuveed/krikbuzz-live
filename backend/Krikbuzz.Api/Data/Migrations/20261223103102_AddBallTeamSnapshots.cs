using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Krikbuzz.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBallTeamSnapshots : Migration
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
                            ADD COLUMN IF NOT EXISTS "HomeTeam" character varying(100) NOT NULL DEFAULT '';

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
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF to_regclass('public."Balls"') IS NOT NULL THEN
                        ALTER TABLE "Balls"
                            DROP COLUMN IF EXISTS "AwayTeam",
                            DROP COLUMN IF EXISTS "HomeTeam";
                    END IF;
                END $$;
                """);
        }
    }
}
