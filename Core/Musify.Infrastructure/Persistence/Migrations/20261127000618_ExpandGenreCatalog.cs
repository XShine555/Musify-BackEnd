using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExpandGenreCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:genre", "acid_jazz,alternative,alternative_rock,ambient,atmospheric,blues,blues_rock,bossa_nova,breakbeat,celtic,chanson,chillout,choir,classic_rock,classical,club,contemporary,country,dance,dark_ambient,darkwave,deep_house,disco,downtempo,drum_and_bass,dub,dubstep,easy_listening,edm,electronic,electronica,electropop,ethno,eurodance,experimental,folk,funk,fusion,groove,grunge,hard,hard_rock,hip_hop,house,idm,improvisation,indie,industrial,instrumental_pop,instrumental_rock,jazz,jazz_fusion,k_pop,latin,lofi,lounge,medieval,metal,minimal,new_age,new_wave,orchestral,pop,pop_folk,pop_rock,post_rock,progressive,psychedelic,punk,punk_rock,rap,reggae,reggaeton,rn_b,rock,rock_and_roll,singer_songwriter,soul,soundtrack,swing,symphonic,synthpop,techno,trance,trip_hop,world,world_fusion")
                .OldAnnotation("Npgsql:Enum:genre", "ambient,blues,classical,country,drum_and_bass,dubstep,electronic,folk,funk,hip_hop,house,indie,jazz,k_pop,latin,lofi,metal,pop,punk,reggae,reggaeton,rn_b,rock,soul,techno,trance");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // PostgreSQL cannot remove an enum value. The cast aborts the rollback if a new genre is in use.
            migrationBuilder.Sql("""
                ALTER TYPE genre RENAME TO genre_expanded;

                CREATE TYPE genre AS ENUM (
                    'ambient', 'blues', 'classical', 'country', 'drum_and_bass', 'dubstep', 'electronic',
                    'folk', 'funk', 'hip_hop', 'house', 'indie', 'jazz', 'k_pop', 'latin', 'lofi',
                    'metal', 'pop', 'punk', 'reggae', 'reggaeton', 'rn_b', 'rock', 'soul', 'techno', 'trance'
                );

                ALTER TABLE "TrackTags" ALTER COLUMN "Tag" TYPE genre USING ("Tag"::text::genre);

                DROP TYPE genre_expanded;
                """);
        }
    }
}
