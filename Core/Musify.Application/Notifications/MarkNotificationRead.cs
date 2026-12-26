using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Notifications
{
    public union MarkNotificationReadResult(Success, NotFound, Failure);

    public record MarkNotificationReadCommand(long UserId, Guid NotificationId)
        : ICommand<MarkNotificationReadResult>;

    public class MarkNotificationReadCommandHandler(
        IDatabase database,
        TimeProvider timeProvider,
        ILogger<MarkNotificationReadCommandHandler> logger)
        : ICommandHandler<MarkNotificationReadCommand, MarkNotificationReadResult>
    {
        public async ValueTask<MarkNotificationReadResult> Handle(
            MarkNotificationReadCommand request,
            CancellationToken cancellationToken)
        {
            var notification = await database.Notifications
                .SingleOrDefaultAsync(
                    item => item.Id == request.NotificationId && item.RecipientUserId == request.UserId,
                    cancellationToken);
            if (notification == null)
            {
                logger.LogInformation(
                    "Notification {NotificationId} not found for user {UserId}",
                    request.NotificationId,
                    request.UserId);
                return new NotFound($"Notification {request.NotificationId} not found");
            }

            if (!notification.ReadAt.HasValue)
                notification.ReadAt = timeProvider.GetUtcNow().UtcDateTime;

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Notification {NotificationId} was removed by another request", request.NotificationId);
                return new NotFound($"Notification {request.NotificationId} not found");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to mark notification {NotificationId} as read", request.NotificationId);
                return new Failure($"Failed to mark notification {request.NotificationId} as read");
            }

            return new Success();
        }
    }
}
