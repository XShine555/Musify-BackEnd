using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Musify.Domain.Entities.Listening;

namespace Musify.Infrastructure.Persistence.ModelConfigurations
{
    class ListeningModelConfiguration : IEntityTypeConfiguration<ListeningHistory>
    {
        public void Configure(EntityTypeBuilder<ListeningHistory> builder)
        {
            builder.HasIndex(history => new { history.UserId, history.ListenedAt });

            // Not filtered by IsCounted: deleting a track also has to find its uncounted listens.
            builder.HasIndex(history => new { history.TrackId, history.IsCounted });
        }
    }
}
