using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Musify.Domain.Entities.Users;

namespace Musify.Infrastructure.Persistence.ModelConfigurations
{
    class UsersModelConfiguration
        : IEntityTypeConfiguration<UserFollow>,
          IEntityTypeConfiguration<UserHasTrack>
    {
        public void Configure(EntityTypeBuilder<UserFollow> builder)
        {
            builder.HasOne(follow => follow.Follower)
                .WithMany()
                .HasForeignKey(follow => follow.FollowerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(follow => follow.Followed)
                .WithMany()
                .HasForeignKey(follow => follow.FollowedId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(follow => new { follow.FollowerId, follow.FollowedId })
                .IsUnique();
        }

        public void Configure(EntityTypeBuilder<UserHasTrack> builder)
        {
            builder.HasIndex(userTrack => new { userTrack.UserId, userTrack.TrackId })
                .IsUnique();
        }
    }
}
