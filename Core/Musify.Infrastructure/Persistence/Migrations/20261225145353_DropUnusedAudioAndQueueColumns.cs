using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropUnusedAudioAndQueueColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DownloadRequested",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "LastRetryAt",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "RetryCount",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "IsPriority",
                table: "PlayBackQueueEntries");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DownloadRequested",
                table: "Tracks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastRetryAt",
                table: "Tracks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RetryCount",
                table: "Tracks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsPriority",
                table: "PlayBackQueueEntries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // 2 is the manual section, which is what the flag meant.
            migrationBuilder.Sql("""
                UPDATE "PlayBackQueueEntries" SET "IsPriority" = TRUE WHERE "Section" = 2;
                """);
        }
    }
}
