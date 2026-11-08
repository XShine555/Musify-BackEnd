using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    public partial class NormalizePlayBackQueue : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PlayBackCommandReceipts");
            migrationBuilder.DropTable(name: "PlayBackSessions");

            migrationBuilder.CreateTable(
                name: "PlayBackSessions",
                columns: table => new
                {
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    CurrentEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    ContextType = table.Column<int>(type: "integer", nullable: true),
                    ContextId = table.Column<Guid>(type: "uuid", nullable: true),
                    ContextLibrarySort = table.Column<int>(type: "integer", nullable: true),
                    Shuffle = table.Column<bool>(type: "boolean", nullable: false),
                    Repeat = table.Column<int>(type: "integer", nullable: false),
                    ActiveDeviceId = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PositionSeconds = table.Column<double>(type: "double precision", nullable: false),
                    IsPlaying = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayBackSessions", row => row.UserId);
                });

            migrationBuilder.CreateTable(
                name: "PlayBackCommandReceipts",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Fingerprint = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayBackCommandReceipts", row => row.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlayBackQueueEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    TrackId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    OriginalOrder = table.Column<long>(type: "bigint", nullable: false),
                    Origin = table.Column<int>(type: "integer", nullable: false),
                    IsPriority = table.Column<bool>(type: "boolean", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayBackQueueEntries", row => row.Id);
                    table.ForeignKey(
                        name: "FK_PlayBackQueueEntries_PlayBackSessions_UserId",
                        column: row => row.UserId,
                        principalTable: "PlayBackSessions",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayBackQueueEntries_UserId_Position",
                table: "PlayBackQueueEntries",
                columns: new[] { "UserId", "Position" });

            migrationBuilder.CreateTable(
                name: "PlayBackContextSelectionTracks",
                columns: table => new
                {
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    TrackId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayBackContextSelectionTracks", row => new { row.UserId, row.Position });
                    table.ForeignKey(
                        name: "FK_PlayBackContextSelectionTracks_PlayBackSessions_UserId",
                        column: row => row.UserId,
                        principalTable: "PlayBackSessions",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PlayBackCommandReceipts");
            migrationBuilder.DropTable(name: "PlayBackQueueEntries");
            migrationBuilder.DropTable(name: "PlayBackContextSelectionTracks");
            migrationBuilder.DropTable(name: "PlayBackSessions");

            migrationBuilder.CreateTable(
                name: "PlayBackCommandReceipts",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Fingerprint = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayBackCommandReceipts", row => row.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlayBackSessions",
                columns: table => new
                {
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayBackSessions", row => row.UserId);
                });
        }
    }
}
