using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Musify.Domain.Entities.Notifications;

namespace Musify.Infrastructure.Persistence.ModelConfigurations
{
    class NotificationsModelConfiguration : IEntityTypeConfiguration<Notification>
    {
        public void Configure(EntityTypeBuilder<Notification> builder)
        {
            builder.HasOne(notification => notification.Recipient)
                .WithMany()
                .HasForeignKey(notification => notification.RecipientUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(notification => notification.Actor)
                .WithMany()
                .HasForeignKey(notification => notification.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(notification => new { notification.RecipientUserId, notification.CreatedAt });
        }
    }
}
