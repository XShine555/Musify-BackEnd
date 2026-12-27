using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Sagas;

namespace Musify.Infrastructure.Persistence.ModelConfigurations
{
    class PlayListsModelConfiguration
        : IEntityTypeConfiguration<PlayList>,
          IEntityTypeConfiguration<PlayListHasTrack>,
          IEntityTypeConfiguration<PlayListCoAuthor>,
          IEntityTypeConfiguration<PlayListProcessingState>
    {
        public void Configure(EntityTypeBuilder<PlayList> builder)
        {
            builder.Property(playList => playList.Visibility)
                .HasDefaultValue(PlaylistVisibility.Private);

            builder.HasIndex(playList => playList.FeaturedAt)
                .HasFilter("\"FeaturedAt\" IS NOT NULL");

            builder.OwnsOne(playList => playList.Pictures, pictures =>
            {
                pictures.Property(p => p.OriginalName).HasColumnName("OriginalPictureName").HasMaxLength(64).IsRequired(required: false);
                pictures.Property(p => p.OriginalKey).HasColumnName("OriginalPictureKey").HasMaxLength(512);
                pictures.Property(p => p.SmallName).HasColumnName("SmallPictureName").HasMaxLength(64).IsRequired(required: false);
                pictures.Property(p => p.MediumName).HasColumnName("MediumPictureName").HasMaxLength(64).IsRequired(required: false);
                pictures.Property(p => p.LargeName).HasColumnName("LargePictureName").HasMaxLength(64).IsRequired(required: false);
            });

            builder.Navigation(playList => playList.Pictures).IsRequired(required: false);
        }

        public void Configure(EntityTypeBuilder<PlayListHasTrack> builder)
        {
            builder.HasIndex(playListTrack => new { playListTrack.PlayListId, playListTrack.TrackId })
                .IsUnique();
        }

        public void Configure(EntityTypeBuilder<PlayListCoAuthor> builder)
        {
            builder.HasOne(coAuthor => coAuthor.PlayList)
                .WithMany(playList => playList.CoAuthors)
                .HasForeignKey(coAuthor => coAuthor.PlayListId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(coAuthor => coAuthor.User)
                .WithMany()
                .HasForeignKey(coAuthor => coAuthor.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(coAuthor => coAuthor.InvitedByUser)
                .WithMany()
                .HasForeignKey(coAuthor => coAuthor.InvitedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(coAuthor => new { coAuthor.PlayListId, coAuthor.UserId })
                .IsUnique();

            builder.HasIndex(coAuthor => new { coAuthor.UserId, coAuthor.Status });
        }

        public void Configure(EntityTypeBuilder<PlayListProcessingState> builder)
        {
            builder.HasKey(state => state.CorrelationId);
            builder.Property(state => state.CorrelationId).ValueGeneratedNever();
            builder.Property(state => state.CurrentState).HasMaxLength(64);
        }
    }
}
