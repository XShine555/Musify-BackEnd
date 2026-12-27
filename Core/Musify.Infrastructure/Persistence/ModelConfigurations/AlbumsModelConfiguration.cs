using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Musify.Domain.Entities.Albums;
using Musify.Infrastructure.MassTransit.Sagas;

namespace Musify.Infrastructure.Persistence.ModelConfigurations
{
    class AlbumsModelConfiguration
        : IEntityTypeConfiguration<Album>,
          IEntityTypeConfiguration<AlbumHasTrack>,
          IEntityTypeConfiguration<AlbumProcessingState>
    {
        public void Configure(EntityTypeBuilder<Album> builder)
        {
            builder.OwnsOne(album => album.Pictures, pictures =>
            {
                pictures.Property(p => p.OriginalName).HasColumnName("OriginalPictureName").HasMaxLength(64);
                pictures.Property(p => p.OriginalKey).HasColumnName("OriginalPictureKey").HasMaxLength(512);
                pictures.Property(p => p.SmallName).HasColumnName("SmallPictureName").HasMaxLength(64);
                pictures.Property(p => p.MediumName).HasColumnName("MediumPictureName").HasMaxLength(64);
                pictures.Property(p => p.LargeName).HasColumnName("LargePictureName").HasMaxLength(64);
            });

            builder.Navigation(album => album.Pictures).IsRequired(required: false);

            builder.HasOne(album => album.Owner)
                .WithMany()
                .HasForeignKey(album => album.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        }

        public void Configure(EntityTypeBuilder<AlbumHasTrack> builder)
        {
            builder.HasOne(albumTrack => albumTrack.Album)
                .WithMany(album => album.AlbumTracks)
                .HasForeignKey(albumTrack => albumTrack.AlbumId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(albumTrack => albumTrack.Track)
                .WithMany(track => track.AlbumTracks)
                .HasForeignKey(albumTrack => albumTrack.TrackId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(albumTrack => new { albumTrack.AlbumId, albumTrack.TrackId })
                .IsUnique();
        }

        public void Configure(EntityTypeBuilder<AlbumProcessingState> builder)
        {
            builder.HasKey(state => state.CorrelationId);
            builder.Property(state => state.CorrelationId).ValueGeneratedNever();
            builder.Property(state => state.CurrentState).HasMaxLength(64);
        }
    }
}
