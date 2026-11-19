using Musify.Application.PlayBack.Models;
using Musify.Application.Shared.Results;

namespace Musify.Application.PlayBack.Services
{
    public union PlayBackOperationResult(Success, ValidationFailed, Conflict, NotFound) : IAppResult<Success>;

    public union PlayBackEntriesResult(List<QueueEntry>, ValidationFailed, NotFound) : IAppResult<List<QueueEntry>>;

    public union PlayBackEntryResult(QueueEntry, ValidationFailed) : IAppResult<QueueEntry>;

    public union PlayBackReceiptResult(bool, Conflict) : IAppResult<bool>;
}
