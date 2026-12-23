using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Krikbuzz.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBatterIdentityAndCommentary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BatterName",
                table: "Balls",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "Arjun Mehta");

            migrationBuilder.AddColumn<int>(
                name: "CommentaryAttempts",
                table: "Balls",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CommentaryRetryAfterUtc",
                table: "Balls",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CommentaryStatus",
                table: "Balls",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "skipped");

            migrationBuilder.AddColumn<string>(
                name: "NonStrikerName",
                table: "Balls",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "Rohan Verma");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BatterName",
                table: "Balls");

            migrationBuilder.DropColumn(
                name: "CommentaryAttempts",
                table: "Balls");

            migrationBuilder.DropColumn(
                name: "CommentaryRetryAfterUtc",
                table: "Balls");

            migrationBuilder.DropColumn(
                name: "CommentaryStatus",
                table: "Balls");

            migrationBuilder.DropColumn(
                name: "NonStrikerName",
                table: "Balls");
        }
    }
}
