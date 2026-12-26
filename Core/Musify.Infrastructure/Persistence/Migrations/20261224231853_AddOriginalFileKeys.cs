using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOriginalFileKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OriginalAudioKey",
                table: "Tracks",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OriginalPictureKey",
                table: "Tracks",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OriginalPictureKey",
                table: "PlayLists",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OriginalPictureKey",
                table: "Albums",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OriginalAudioKey",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "OriginalPictureKey",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "OriginalPictureKey",
                table: "PlayLists");

            migrationBuilder.DropColumn(
                name: "OriginalPictureKey",
                table: "Albums");
        }
    }
}
