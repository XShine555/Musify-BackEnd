using Musify.Application.Contracts;
using Musify.Domain.Entities.Administration;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration.Services
{
    public class AdminActivityRecorder(IDatabase database, TimeProvider timeProvider)
    {
        public void Record(
            long actorUserId,
            AdminResourceKind resourceKind,
            Guid resourceId,
            string resourceName,
            AdminChange change,
            string reason)
        {
            database.AdminActivities.Add(new AdminActivity
            {
                ActorUserId = actorUserId,
                ResourceKind = resourceKind,
                ResourceId = resourceId,
                ResourceName = resourceName,
                Change = change,
                Reason = reason.Trim(),
                OccurredAt = timeProvider.GetUtcNow().UtcDateTime
            });
        }
    }
}
