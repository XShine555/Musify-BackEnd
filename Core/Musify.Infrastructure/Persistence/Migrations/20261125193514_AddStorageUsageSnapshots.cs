using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStorageUsageSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StorageUsageSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MeasuredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AudioBytes = table.Column<long>(type: "bigint", nullable: false),
                    ImageBytes = table.Column<long>(type: "bigint", nullable: false),
                    MetadataBytes = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageUsageSnapshots", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StorageUsageSnapshots_MeasuredAt",
                table: "StorageUsageSnapshots",
                column: "MeasuredAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StorageUsageSnapshots");
        }
    }
}
