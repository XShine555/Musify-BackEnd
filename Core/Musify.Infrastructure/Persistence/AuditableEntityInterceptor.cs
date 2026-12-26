using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Musify.Domain.Abstractions;

namespace Musify.Infrastructure.Persistence
{
    public sealed class AuditableEntityInterceptor(TimeProvider timeProvider) : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            ApplyTimestamps(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken)
        {
            ApplyTimestamps(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        void ApplyTimestamps(DbContext? context)
        {
            if (context == null)
                return;

            context.ChangeTracker.DetectChanges();

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var changedOwnedEntries = context.ChangeTracker.Entries()
                .Where(entry => entry.Metadata.IsOwned()
                    && (entry.State == EntityState.Added
                        || entry.State == EntityState.Modified
                        || entry.State == EntityState.Deleted))
                .ToList();

            foreach (var entry in context.ChangeTracker.Entries<IAuditable>())
            {
                if (entry.State == EntityState.Added)
                {
                    entry.Entity.CreatedAt = now;
                    entry.Entity.UpdatedAt = now;
                }
                else if (entry.State == EntityState.Modified
                    || (entry.State == EntityState.Unchanged && changedOwnedEntries.Any(owned => IsOwnedBy(owned, entry))))
                {
                    entry.Property(nameof(IAuditable.UpdatedAt)).CurrentValue = now;
                }
            }
        }

        // Compares keys, not navigations: the owner no longer points to an owned entry that was replaced or removed.
        static bool IsOwnedBy(EntityEntry owned, EntityEntry owner)
        {
            var ownership = owned.Metadata.FindOwnership();
            if (ownership == null || ownership.PrincipalEntityType != owner.Metadata)
                return false;

            var ownerKey = ownership.PrincipalKey.Properties.Select(property => owner.Property(property).CurrentValue);

            return ownership.Properties
                .Select(property => owned.Property(property).CurrentValue)
                .SequenceEqual(ownerKey);
        }
    }
}
