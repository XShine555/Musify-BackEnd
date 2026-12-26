using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueUserTrack : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The repeated rows are identical apart from their id, which nothing references.
            migrationBuilder.Sql("""
                DELETE FROM "UserHasTrack" AS duplicate
                USING "UserHasTrack" AS kept
                WHERE duplicate."UserId" = kept."UserId"
                    AND duplicate."TrackId" = kept."TrackId"
                    AND kept."Id" < duplicate."Id";
                """);

            migrationBuilder.DropIndex(
                name: "IX_UserHasTrack_UserId",
                table: "UserHasTrack");

            migrationBuilder.CreateIndex(
                name: "IX_UserHasTrack_UserId_TrackId",
                table: "UserHasTrack",
                columns: new[] { "UserId", "TrackId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserHasTrack_UserId_TrackId",
                table: "UserHasTrack");

            migrationBuilder.CreateIndex(
                name: "IX_UserHasTrack_UserId",
                table: "UserHasTrack",
                column: "UserId");
        }
    }
}
