using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddContinuousPlayBackQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsAutoplayEnabled",
                table: "PlayBackSessions",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPlayed",
                table: "PlayBackQueueEntries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Section",
                table: "PlayBackQueueEntries",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "PlayBackAutoplayTracks",
                columns: table => new
                {
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    TrackId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayBackAutoplayTracks", x => new { x.UserId, x.TrackId });
                    table.ForeignKey(
                        name: "FK_PlayBackAutoplayTracks_PlayBackSessions_UserId",
                        column: x => x.UserId,
                        principalTable: "PlayBackSessions",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlayBackAutoplayTracks_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TrackTags_Tag_TrackId",
                table: "TrackTags",
                columns: new[] { "Tag", "TrackId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayBackAutoplayTracks_TrackId",
                table: "PlayBackAutoplayTracks",
                column: "TrackId");

            migrationBuilder.Sql("""
                UPDATE "PlayBackQueueEntries"
                SET "Section" = 2
                WHERE "IsPriority";
                """);

            migrationBuilder.Sql("""
                UPDATE "PlayBackQueueEntries" AS entry
                SET "IsPlayed" = TRUE
                FROM "PlayBackSessions" AS session, "PlayBackQueueEntries" AS current
                WHERE session."UserId" = entry."UserId"
                    AND current."Id" = session."CurrentEntryId"
                    AND entry."Position" < current."Position";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayBackAutoplayTracks");

            migrationBuilder.DropIndex(
                name: "IX_TrackTags_Tag_TrackId",
                table: "TrackTags");

            migrationBuilder.DropColumn(
                name: "IsAutoplayEnabled",
                table: "PlayBackSessions");

            migrationBuilder.DropColumn(
                name: "IsPlayed",
                table: "PlayBackQueueEntries");

            migrationBuilder.DropColumn(
                name: "Section",
                table: "PlayBackQueueEntries");
        }
    }
}
