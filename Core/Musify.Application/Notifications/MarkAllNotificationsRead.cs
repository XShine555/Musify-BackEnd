using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Notifications
{
    public union MarkAllNotificationsReadResult(Success, Failure);

    public record MarkAllNotificationsReadCommand(long UserId)
        : ICommand<MarkAllNotificationsReadResult>;

    public class MarkAllNotificationsReadCommandHandler(
        IDatabase database,
        TimeProvider timeProvider,
        ILogger<MarkAllNotificationsReadCommandHandler> logger)
        : ICommandHandler<MarkAllNotificationsReadCommand, MarkAllNotificationsReadResult>
    {
        public async ValueTask<MarkAllNotificationsReadResult> Handle(
            MarkAllNotificationsReadCommand request,
            CancellationToken cancellationToken)
        {
            DateTime? readAt = timeProvider.GetUtcNow().UtcDateTime;

            try
            {
                await database.Notifications
                    .Where(notification => notification.RecipientUserId == request.UserId && !notification.ReadAt.HasValue)
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(notification => notification.ReadAt, readAt),
                        cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to mark notifications of user {UserId} as read", request.UserId);
                return new Failure($"Failed to mark notifications of user {request.UserId} as read");
            }

            return new Success();
        }
    }
}
