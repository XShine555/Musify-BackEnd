using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UseNoneForPlayBackContextEnums : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "PlayBackSessions"
                SET "ContextType" = COALESCE("ContextType", 0),
                    "ContextLibrarySort" = COALESCE("ContextLibrarySort", 0)
                WHERE "ContextType" IS NULL OR "ContextLibrarySort" IS NULL;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "ContextType",
                table: "PlayBackSessions",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ContextLibrarySort",
                table: "PlayBackSessions",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "ContextType",
                table: "PlayBackSessions",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<int>(
                name: "ContextLibrarySort",
                table: "PlayBackSessions",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.Sql("""
                UPDATE "PlayBackSessions"
                SET "ContextType" = NULLIF("ContextType", 0),
                    "ContextLibrarySort" = NULLIF("ContextLibrarySort", 0)
                WHERE "ContextType" = 0 OR "ContextLibrarySort" = 0;
                """);
        }
    }
}
