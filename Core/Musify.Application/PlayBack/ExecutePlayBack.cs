using ErrorOr;
using Mediator;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;

namespace Musify.Application.PlayBack
{
    public record ExecutePlayBackCommand(long UserId, PlayBackCommand Command)
        : ICommand<ErrorOr<PlayBackSnapShot>>;

    public class ExecutePlayBackCommandHandler(PlayBackService playBackService)
        : ICommandHandler<ExecutePlayBackCommand, ErrorOr<PlayBackSnapShot>>
    {
        public ValueTask<ErrorOr<PlayBackSnapShot>> Handle(
            ExecutePlayBackCommand command,
            CancellationToken cancellationToken)
        {
            return new ValueTask<ErrorOr<PlayBackSnapShot>>(
                playBackService.ExecuteAsync(command.UserId, command.Command, cancellationToken));
        }
    }
}
