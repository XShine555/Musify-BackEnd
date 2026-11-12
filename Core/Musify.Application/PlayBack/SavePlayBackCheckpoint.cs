using ErrorOr;
using Mediator;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Services;

namespace Musify.Application.PlayBack
{
    public record SavePlayBackCheckpointCommand(
        long UserId,
        PlayBackCommandMetadata Metadata,
        CheckpointPlayBackOperation Operation)
        : ICommand<ErrorOr<Success>>;

    public class SavePlayBackCheckpointCommandHandler(PlayBackCommandExecutor playBackCommandExecutor)
        : ICommandHandler<SavePlayBackCheckpointCommand, ErrorOr<Success>>
    {
        public ValueTask<ErrorOr<Success>> Handle(
            SavePlayBackCheckpointCommand command,
            CancellationToken cancellationToken)
        {
            return new ValueTask<ErrorOr<Success>>(
                playBackCommandExecutor.ExecuteAsync(
                    command.UserId,
                    new PlayBackCommand(command.Metadata, command.Operation),
                    cancellationToken));
        }
    }
}
