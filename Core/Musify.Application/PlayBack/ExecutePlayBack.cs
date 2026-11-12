using ErrorOr;
using Mediator;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;

namespace Musify.Application.PlayBack
{
    public record ExecutePlayBackCommand(long UserId, PlayBackCommand Command)
        : ICommand<ErrorOr<PlayBackSnapShot>>;

    public class ExecutePlayBackCommandHandler(
        PlayBackCommandExecutor playBackCommandExecutor,
        PlayBackSnapShotReader snapshotReader)
        : ICommandHandler<ExecutePlayBackCommand, ErrorOr<PlayBackSnapShot>>
    {
        public async ValueTask<ErrorOr<PlayBackSnapShot>> Handle(
            ExecutePlayBackCommand command,
            CancellationToken cancellationToken)
        {
            var result = await playBackCommandExecutor.ExecuteAsync(
                command.UserId,
                command.Command,
                cancellationToken);

            if (result.IsError)
                return result.Errors;

            return await snapshotReader.GetAsync(command.UserId, cancellationToken);
        }
    }
}
