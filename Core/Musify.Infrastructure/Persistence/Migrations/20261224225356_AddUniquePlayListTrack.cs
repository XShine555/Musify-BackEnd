using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUniquePlayListTrack : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Two simultaneous requests could add the same track twice. Keep the first position of each track.
            migrationBuilder.Sql("""
                DELETE FROM "PlayListHasTrack" AS duplicate
                USING "PlayListHasTrack" AS kept
                WHERE duplicate."PlayListId" = kept."PlayListId"
                    AND duplicate."TrackId" = kept."TrackId"
                    AND (kept."Position", kept."Id") < (duplicate."Position", duplicate."Id");
                """);

            migrationBuilder.DropIndex(
                name: "IX_PlayListHasTrack_PlayListId",
                table: "PlayListHasTrack");

            migrationBuilder.CreateIndex(
                name: "IX_PlayListHasTrack_PlayListId_TrackId",
                table: "PlayListHasTrack",
                columns: new[] { "PlayListId", "TrackId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PlayListHasTrack_PlayListId_TrackId",
                table: "PlayListHasTrack");

            migrationBuilder.CreateIndex(
                name: "IX_PlayListHasTrack_PlayListId",
                table: "PlayListHasTrack",
                column: "PlayListId");
        }
    }
}
