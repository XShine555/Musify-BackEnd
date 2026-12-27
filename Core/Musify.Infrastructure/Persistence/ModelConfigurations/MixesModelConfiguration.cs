using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Musify.Domain.Entities.Mixes;

namespace Musify.Infrastructure.Persistence.ModelConfigurations
{
    class MixesModelConfiguration
        : IEntityTypeConfiguration<Mix>,
          IEntityTypeConfiguration<MixItem>
    {
        public void Configure(EntityTypeBuilder<Mix> builder)
        {
            builder.HasIndex(mix => new { mix.UserId, mix.Position });
        }

        public void Configure(EntityTypeBuilder<MixItem> builder)
        {
            builder.HasOne(item => item.Mix)
                .WithMany(mix => mix.Items)
                .HasForeignKey(item => item.MixId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(item => item.Track)
                .WithMany()
                .HasForeignKey(item => item.TrackId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(item => new { item.MixId, item.Position });
        }
    }
}
