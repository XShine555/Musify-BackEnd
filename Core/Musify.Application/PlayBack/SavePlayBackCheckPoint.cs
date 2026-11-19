using Mediator;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Services;
using Musify.Application.Shared.Results;

namespace Musify.Application.PlayBack
{
    public union SavePlayBackCheckpointResult(Success, ValidationFailed, Conflict, NotFound) : IAppResult<Success>;

    public record SavePlayBackCheckpointCommand(
        long UserId,
        PlayBackCommandMetadata Metadata,
        CheckpointPlayBackOperation Operation)
        : ICommand<SavePlayBackCheckpointResult>;

    public class SavePlayBackCheckpointCommandHandler(PlayBackCommandExecutor playBackCommandExecutor)
        : ICommandHandler<SavePlayBackCheckpointCommand, SavePlayBackCheckpointResult>
    {
        public async ValueTask<SavePlayBackCheckpointResult> Handle(
            SavePlayBackCheckpointCommand command,
            CancellationToken cancellationToken)
        {
            var result = await playBackCommandExecutor.ExecuteAsync(
                command.UserId,
                new PlayBackCommand(command.Metadata, command.Operation),
                cancellationToken);

            return result switch
            {
                Success success => success,
                ValidationFailed error => error,
                Conflict error => error,
                NotFound error => error,
            };
        }
    }
}
