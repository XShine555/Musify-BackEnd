using Musify.Application.PlayBack.Models;
using Musify.Application.Shared.Results;

namespace Musify.Application.PlayBack.Services
{
    public union PlayBackOperationResult(Success, ValidationFailed, Conflict, NotFound);

    public union PlayBackEntriesResult(List<QueueEntry>, ValidationFailed, NotFound);

    public union PlayBackEntryResult(QueueEntry, ValidationFailed);

    public union PlayBackReceiptResult(bool, Conflict);
}
