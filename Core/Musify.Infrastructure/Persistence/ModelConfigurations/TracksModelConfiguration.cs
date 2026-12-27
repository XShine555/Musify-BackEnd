using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Musify.Domain.Entities.Tracks;
using Musify.Infrastructure.MassTransit.Sagas;

namespace Musify.Infrastructure.Persistence.ModelConfigurations
{
    class TracksModelConfiguration
        : IEntityTypeConfiguration<Track>,
          IEntityTypeConfiguration<TrackTag>,
          IEntityTypeConfiguration<TrackLike>,
          IEntityTypeConfiguration<TrackCoAuthor>,
          IEntityTypeConfiguration<TrackProcessingState>
    {
        public void Configure(EntityTypeBuilder<Track> builder)
        {
            builder.OwnsOne(track => track.Pictures, pictures =>
            {
                pictures.Property(p => p.OriginalName).HasColumnName("OriginalPictureName").HasMaxLength(64);
                pictures.Property(p => p.OriginalKey).HasColumnName("OriginalPictureKey").HasMaxLength(512);
                pictures.Property(p => p.SmallName).HasColumnName("SmallPictureName").HasMaxLength(64);
                pictures.Property(p => p.MediumName).HasColumnName("MediumPictureName").HasMaxLength(64);
                pictures.Property(p => p.LargeName).HasColumnName("LargePictureName").HasMaxLength(64);
                pictures.Property(p => p.ProcessingStatus).HasColumnName("PicturesProcessingStatus");
            });

            builder.Navigation(track => track.Pictures).IsRequired();

            builder.OwnsOne(track => track.Audio, audio =>
            {
                audio.Property(a => a.OriginalName).HasColumnName("OriginalAudioName").HasMaxLength(64);
                audio.Property(a => a.OriginalKey).HasColumnName("OriginalAudioKey").HasMaxLength(512);
                audio.Property(a => a.FolderName).HasColumnName("AudioFolderName").HasMaxLength(64);
                audio.Property(a => a.TranscodeStatus).HasColumnName("AudioTranscodeProcessingStatus");
            });

            builder.Navigation(track => track.Audio).IsRequired();

            builder.HasOne(track => track.Owner)
                .WithMany()
                .HasForeignKey(track => track.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        }

        public void Configure(EntityTypeBuilder<TrackTag> builder)
        {
            builder.HasOne(trackTag => trackTag.Track)
                .WithMany(track => track.Tags)
                .HasForeignKey(trackTag => trackTag.TrackId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(trackTag => new { trackTag.TrackId, trackTag.Tag })
                .IsUnique();

            builder.HasIndex(trackTag => new { trackTag.Tag, trackTag.TrackId });
        }

        public void Configure(EntityTypeBuilder<TrackLike> builder)
        {
            builder.HasIndex(like => new { like.UserId, like.TrackId })
                .IsUnique();
        }

        public void Configure(EntityTypeBuilder<TrackCoAuthor> builder)
        {
            builder.HasOne(coAuthor => coAuthor.Track)
                .WithMany(track => track.CoAuthors)
                .HasForeignKey(coAuthor => coAuthor.TrackId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(coAuthor => coAuthor.User)
                .WithMany()
                .HasForeignKey(coAuthor => coAuthor.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(coAuthor => coAuthor.InvitedByUser)
                .WithMany()
                .HasForeignKey(coAuthor => coAuthor.InvitedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(coAuthor => new { coAuthor.TrackId, coAuthor.UserId })
                .IsUnique();

            builder.HasIndex(coAuthor => new { coAuthor.UserId, coAuthor.Status });
        }

        public void Configure(EntityTypeBuilder<TrackProcessingState> builder)
        {
            builder.HasKey(state => state.CorrelationId);
            builder.Property(state => state.CorrelationId).ValueGeneratedNever();
            builder.Property(state => state.CurrentState).HasMaxLength(64);
        }
    }
}
