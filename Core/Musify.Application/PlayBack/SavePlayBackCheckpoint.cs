using ErrorOr;
using Mediator;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Services;

namespace Musify.Application.PlayBack
{
    public record SavePlayBackCheckpointCommand(long UserId, PlayBackCommand Command)
        : ICommand<ErrorOr<Success>>;

    public class SavePlayBackCheckpointCommandHandler(PlayBackService playBackService)
        : ICommandHandler<SavePlayBackCheckpointCommand, ErrorOr<Success>>
    {
        public ValueTask<ErrorOr<Success>> Handle(
            SavePlayBackCheckpointCommand command,
            CancellationToken cancellationToken)
        {
            return new ValueTask<ErrorOr<Success>>(
                playBackService.CheckpointAsync(command.UserId, command.Command, cancellationToken));
        }
    }
}
