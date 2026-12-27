using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IndexListeningHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ListeningHistory_TrackId",
                table: "ListeningHistory");

            migrationBuilder.DropIndex(
                name: "IX_ListeningHistory_UserId",
                table: "ListeningHistory");

            migrationBuilder.CreateIndex(
                name: "IX_ListeningHistory_TrackId_IsCounted",
                table: "ListeningHistory",
                columns: new[] { "TrackId", "IsCounted" });

            migrationBuilder.CreateIndex(
                name: "IX_ListeningHistory_UserId_ListenedAt",
                table: "ListeningHistory",
                columns: new[] { "UserId", "ListenedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ListeningHistory_TrackId_IsCounted",
                table: "ListeningHistory");

            migrationBuilder.DropIndex(
                name: "IX_ListeningHistory_UserId_ListenedAt",
                table: "ListeningHistory");

            migrationBuilder.CreateIndex(
                name: "IX_ListeningHistory_TrackId",
                table: "ListeningHistory",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_ListeningHistory_UserId",
                table: "ListeningHistory",
                column: "UserId");
        }
    }
}
