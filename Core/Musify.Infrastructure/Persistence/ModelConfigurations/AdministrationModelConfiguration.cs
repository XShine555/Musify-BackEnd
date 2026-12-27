using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Musify.Domain.Entities.Administration;

namespace Musify.Infrastructure.Persistence.ModelConfigurations
{
    class AdministrationModelConfiguration
        : IEntityTypeConfiguration<AdminActivity>,
          IEntityTypeConfiguration<StorageUsageSnapshot>
    {
        public void Configure(EntityTypeBuilder<AdminActivity> builder)
        {
            builder.HasOne(activity => activity.Actor)
                .WithMany()
                .HasForeignKey(activity => activity.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(activity => activity.OccurredAt);
            builder.HasIndex(activity => new { activity.ResourceKind, activity.ResourceId });
        }

        public void Configure(EntityTypeBuilder<StorageUsageSnapshot> builder)
        {
            builder.HasIndex(snapshot => snapshot.MeasuredAt);
        }
    }
}
