using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMixKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "Mixes",
                type: "integer",
                nullable: true);

            // 1 is the discovery mix and 2 the daily one. Every version wrote these two titles. The position decides for
            // any other title: the discovery mix goes first.
            migrationBuilder.Sql("""
                UPDATE "Mixes"
                SET "Kind" = CASE
                    WHEN "Title" = 'Descubrimiento' THEN 1
                    WHEN "Title" = 'Tu mezcla diaria' THEN 2
                    WHEN "Position" = 0 THEN 1
                    ELSE 2
                END;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "Kind",
                table: "Mixes",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Mixes");
        }
    }
}
