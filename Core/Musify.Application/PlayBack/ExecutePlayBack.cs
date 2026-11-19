using Mediator;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;
using Musify.Application.Shared.Results;

namespace Musify.Application.PlayBack
{
    public union ExecutePlayBackResult(PlayBackSnapShot, ValidationFailed, Conflict, NotFound) : IAppResult<PlayBackSnapShot>;

    public record ExecutePlayBackCommand(long UserId, PlayBackCommand Command)
        : ICommand<ExecutePlayBackResult>;

    public class ExecutePlayBackCommandHandler(
        PlayBackCommandExecutor playBackCommandExecutor,
        PlayBackSnapShotReader snapshotReader)
        : ICommandHandler<ExecutePlayBackCommand, ExecutePlayBackResult>
    {
        public async ValueTask<ExecutePlayBackResult> Handle(
            ExecutePlayBackCommand command,
            CancellationToken cancellationToken)
        {
            var result = await playBackCommandExecutor.ExecuteAsync(
                command.UserId,
                command.Command,
                cancellationToken);

            if (result is ValidationFailed validationFailed)
                return validationFailed;

            if (result is Conflict conflict)
                return conflict;

            if (result is NotFound notFound)
                return notFound;

            return await snapshotReader.GetAsync(command.UserId, cancellationToken);
        }
    }
}
