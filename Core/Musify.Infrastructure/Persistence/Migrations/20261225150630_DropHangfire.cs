using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Musify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropHangfire : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hangfire created these itself, so a database that never ran an earlier Worker does not have them. The
            // schema stays when it holds anything else.
            migrationBuilder.Sql("""
                DROP TABLE IF EXISTS
                    hangfire.aggregatedcounter,
                    hangfire.counter,
                    hangfire.hash,
                    hangfire.jobparameter,
                    hangfire.jobqueue,
                    hangfire.list,
                    hangfire.lock,
                    hangfire.schema,
                    hangfire.server,
                    hangfire.set,
                    hangfire.state,
                    hangfire.job;

                DO $$
                BEGIN
                    DROP SCHEMA IF EXISTS hangfire;
                EXCEPTION
                    WHEN dependent_objects_still_exist THEN
                        RAISE NOTICE 'The hangfire schema has other objects and was kept.';
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The Worker of the previous version creates its tables when it starts.
        }
    }
}
