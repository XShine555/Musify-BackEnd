using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;

namespace Musify.Infrastructure.MassTransit
{
    static class OriginalFileKeys
    {
        /// <summary>
        /// Returns where the original file can be. Its folder belongs to the user who owned the resource when the file
        /// was uploaded, who is not the current owner after a transfer.
        /// </summary>
        public static async Task<IReadOnlyList<string>> FindAsync(
            IDatabase database,
            string? storedKey,
            string originalName,
            long? ownerUserId,
            Func<long, string, string> buildKey,
            CancellationToken cancellationToken)
        {
            // A worker of the previous version replaces the name and leaves the key of the previous file.
            if (storedKey != null && storedKey.EndsWith($"/{originalName}", StringComparison.Ordinal))
                return [storedKey];

            // Rows from before the key was stored. The names are unique, so no other file can match.
            var uploaderUserIds = await database.UploadIntents
                .AsNoTracking()
                .Where(intent => intent.ObjectName == originalName)
                .Select(intent => intent.UserId)
                .ToListAsync(cancellationToken);

            if (ownerUserId.HasValue)
                uploaderUserIds.Add(ownerUserId.Value);

            return uploaderUserIds
                .Distinct()
                .Select(userId => buildKey(userId, originalName))
                .ToArray();
        }
    }
}
