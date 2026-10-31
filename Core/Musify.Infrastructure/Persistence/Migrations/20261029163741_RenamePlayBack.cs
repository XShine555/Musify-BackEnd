using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RenamePlayBack : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_PlaybackSessions",
                table: "PlaybackSessions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PlaybackCommandReceipts",
                table: "PlaybackCommandReceipts");

            migrationBuilder.RenameTable(
                name: "PlaybackSessions",
                newName: "PlayBackSessions");

            migrationBuilder.RenameTable(
                name: "PlaybackCommandReceipts",
                newName: "PlayBackCommandReceipts");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlayBackSessions",
                table: "PlayBackSessions",
                column: "UserId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlayBackCommandReceipts",
                table: "PlayBackCommandReceipts",
                column: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_PlayBackSessions",
                table: "PlayBackSessions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PlayBackCommandReceipts",
                table: "PlayBackCommandReceipts");

            migrationBuilder.RenameTable(
                name: "PlayBackSessions",
                newName: "PlaybackSessions");

            migrationBuilder.RenameTable(
                name: "PlayBackCommandReceipts",
                newName: "PlaybackCommandReceipts");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlaybackSessions",
                table: "PlaybackSessions",
                column: "UserId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlaybackCommandReceipts",
                table: "PlaybackCommandReceipts",
                column: "Id");
        }
    }
}
