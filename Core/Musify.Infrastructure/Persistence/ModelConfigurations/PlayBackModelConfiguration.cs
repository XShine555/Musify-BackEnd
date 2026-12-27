using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Infrastructure.Persistence.ModelConfigurations
{
    class PlayBackModelConfiguration
        : IEntityTypeConfiguration<PlayBackSession>,
          IEntityTypeConfiguration<PlayBackQueueEntry>,
          IEntityTypeConfiguration<PlayBackContextSelectionTrack>,
          IEntityTypeConfiguration<PlayBackAutoplayTrack>,
          IEntityTypeConfiguration<PlayBackCommandReceipt>,
          IEntityTypeConfiguration<PlayBackDevice>
    {
        public void Configure(EntityTypeBuilder<PlayBackSession> builder)
        {
            builder.HasKey(session => session.UserId);

            builder.Property(session => session.Version)
                .IsConcurrencyToken();

            builder.Property(session => session.ContextType)
                .HasConversion<int>();

            builder.Property(session => session.ContextLibrarySort)
                .HasConversion<int>();

            builder.Property(session => session.IsAutoplayEnabled)
                .HasDefaultValue(true);
        }

        public void Configure(EntityTypeBuilder<PlayBackQueueEntry> builder)
        {
            builder.HasKey(entry => entry.Id);
            builder.HasIndex(entry => new { entry.UserId, entry.Position });

            builder.Property(entry => entry.Section)
                .HasDefaultValue(PlayBackQueueSection.Context);

            builder.Property(entry => entry.IsPlayed)
                .HasDefaultValue(false);

            builder.HasOne<PlayBackSession>()
                .WithMany()
                .HasForeignKey(entry => entry.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }

        public void Configure(EntityTypeBuilder<PlayBackContextSelectionTrack> builder)
        {
            builder.HasKey(entry => new { entry.UserId, entry.Position });

            builder.HasOne<PlayBackSession>()
                .WithMany()
                .HasForeignKey(entry => entry.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }

        public void Configure(EntityTypeBuilder<PlayBackAutoplayTrack> builder)
        {
            builder.HasKey(suggested => new { suggested.UserId, suggested.TrackId });

            builder.HasOne<PlayBackSession>()
                .WithMany()
                .HasForeignKey(suggested => suggested.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne<Track>()
                .WithMany()
                .HasForeignKey(suggested => suggested.TrackId)
                .OnDelete(DeleteBehavior.Cascade);
        }

        public void Configure(EntityTypeBuilder<PlayBackCommandReceipt> builder)
        {
            builder.HasIndex(receipt => receipt.CreatedAt);

            builder.Property(receipt => receipt.UpdatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");
        }

        public void Configure(EntityTypeBuilder<PlayBackDevice> builder)
        {
            builder.HasKey(device => new { device.UserId, device.DeviceId });

            builder.Property(device => device.Type)
                .HasConversion<int>();

            builder.HasIndex(device => device.LastSeenAt);
        }
    }
}
