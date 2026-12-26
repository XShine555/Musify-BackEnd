using System.Data;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Domain.Abstractions;

namespace Musify.Infrastructure.MassTransit.Activities.Pictures
{
    static class PictureChangeLock
    {
        /// <summary>
        /// Starts a transaction that holds the row, by updating it to its own values. Two simultaneous changes would
        /// otherwise read the same current picture, and nobody would delete the files of the first one.
        /// </summary>
        public static async Task<IDatabaseTransaction> AcquireAsync<TResource>(
            IDatabase database,
            IQueryable<TResource> resource,
            CancellationToken cancellationToken)
            where TResource : class, IAuditable
        {
            var transaction = await database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            await resource.ExecuteUpdateAsync(
                updates => updates.SetProperty(item => item.UpdatedAt, item => item.UpdatedAt),
                cancellationToken);

            return transaction;
        }
    }
}
