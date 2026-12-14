using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStorageFileCounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "AudioFileCount",
                table: "StorageUsageSnapshots",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ImageFileCount",
                table: "StorageUsageSnapshots",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "MetadataFileCount",
                table: "StorageUsageSnapshots",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AudioFileCount",
                table: "StorageUsageSnapshots");

            migrationBuilder.DropColumn(
                name: "ImageFileCount",
                table: "StorageUsageSnapshots");

            migrationBuilder.DropColumn(
                name: "MetadataFileCount",
                table: "StorageUsageSnapshots");
        }
    }
}
