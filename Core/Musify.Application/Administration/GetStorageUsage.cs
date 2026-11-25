using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration.Responses;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Administration
{
    public union GetStorageUsageResult(StorageUsageApplicationResponse, NotFound);

    public record GetStorageUsageQuery()
        : IQuery<GetStorageUsageResult>;

    public class GetStorageUsageQueryHandler(IDatabase database, StorageUsageConfiguration configuration)
        : IQueryHandler<GetStorageUsageQuery, GetStorageUsageResult>
    {
        public async ValueTask<GetStorageUsageResult> Handle(
            GetStorageUsageQuery request,
            CancellationToken cancellationToken)
        {
            var snapshot = await database.StorageUsageSnapshots
                .AsNoTracking()
                .OrderByDescending(item => item.MeasuredAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (snapshot == null)
                return new NotFound("No storage usage measurement is available yet");

            return StorageUsageApplicationResponse.FromEntity(snapshot, configuration.CapacityBytes);
        }
    }
}
