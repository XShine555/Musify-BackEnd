using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KeepResourcesWithoutTheirFailedPicture : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Playlists and albums were marked as failed (2) when only their picture could not be processed, which hid
            // them. They become active (0). Equal names are those of a picture that was never processed.
            migrationBuilder.Sql("""
                UPDATE "PlayLists"
                SET "OriginalPictureName" = NULL,
                    "SmallPictureName" = NULL,
                    "MediumPictureName" = NULL,
                    "LargePictureName" = NULL
                WHERE "LifeCycleStatus" = 2 AND "SmallPictureName" = "OriginalPictureName";

                UPDATE "PlayLists" SET "LifeCycleStatus" = 0 WHERE "LifeCycleStatus" = 2;

                UPDATE "Albums"
                SET "OriginalPictureName" = NULL,
                    "SmallPictureName" = NULL,
                    "MediumPictureName" = NULL,
                    "LargePictureName" = NULL
                WHERE "LifeCycleStatus" = 2 AND "SmallPictureName" = "OriginalPictureName";

                UPDATE "Albums" SET "LifeCycleStatus" = 0 WHERE "LifeCycleStatus" = 2;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The previous state is not known, and the active one is valid for the previous version.
        }
    }
}
