using ErrorOr;
using Mediator;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;

namespace Musify.Application.PlayBack
{
    public record ExecutePlayBackCommand(long UserId, PlayBackCommand Command)
        : ICommand<ErrorOr<PlayBackSnapshot>>;

    public class ExecutePlayBackCommandHandler(PlayBackService playBackService)
        : ICommandHandler<ExecutePlayBackCommand, ErrorOr<PlayBackSnapshot>>
    {
        public ValueTask<ErrorOr<PlayBackSnapshot>> Handle(
            ExecutePlayBackCommand command,
            CancellationToken cancellationToken)
        {
            return new ValueTask<ErrorOr<PlayBackSnapshot>>(
                playBackService.ExecuteAsync(command.UserId, command.Command, cancellationToken));
        }
    }
}
