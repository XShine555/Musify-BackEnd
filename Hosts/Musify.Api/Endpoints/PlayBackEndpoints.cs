using Musify.Api.Authentication;
using Musify.Api.Extensions;
using Musify.Api.PlayBack;
using Mediator;
using Musify.Application.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Api.DataTransferObjects.PlayBack;

namespace Musify.Api.Endpoints
{
    public static class PlayBackEndpoints
    {
        public static IEndpointRouteBuilder MapPlayBackEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/PlayBack")
                .WithTags("PlayBack")
                .RequireAuthorization();

            group.MapGet("/Queue", GetQueue)
                .WithName("GetPlayBackQueue")
                .Produces<PlayBackSnapshotResponse>();

            group.MapPost("/Queue/Commands", ExecuteCommand)
                .WithName("ExecutePlayBackCommand")
                .Accepts<PlayBackCommandRequest>("application/json")
                .Produces<PlayBackSnapshotResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/Queue/Checkpoint", SaveCheckpoint)
                .WithName("SavePlayBackCheckpoint")
                .Accepts<PlayBackCommandRequest>("application/json")
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status409Conflict);

            app.MapHub<PlayBackHub>("/PlayBack/Hub")
                .RequireAuthorization();

            return app;
        }

        static async Task<IResult> GetQueue(
            IMediator mediator,
            CurrentUser currentUser,
            CancellationToken cancellationToken)
        {
            var snapshot = await mediator.Send(
                new GetPlayBackSnapShotQuery(currentUser.RequiredId),
                cancellationToken);

            return Results.Ok(PlayBackResponseMapper.ToResponse(snapshot));
        }

        static async Task<IResult> ExecuteCommand(
            IMediator mediator,
            CurrentUser currentUser,
            HttpRequest request,
            CancellationToken cancellationToken)
        {
            var command = await PlayBackCommandReader.ReadAsync(request, cancellationToken);

            if (command.IsError)
                return command.ToHttpResult();

            var result = await mediator.Send(
                new ExecutePlayBackCommand(currentUser.RequiredId, command.Value),
                cancellationToken);

            if (result.IsError) return result.ToHttpResult();

            return Results.Ok(PlayBackResponseMapper.ToResponse(result.Value));
        }

        static async Task<IResult> SaveCheckpoint(
            IMediator mediator,
            CurrentUser currentUser,
            HttpRequest request,
            CancellationToken cancellationToken)
        {
            var command = await PlayBackCommandReader.ReadAsync(request, cancellationToken);
            if (command.IsError) return command.ToHttpResult();

            if (command.Value.Operation.Type != PlayBackCommandType.Checkpoint)
            {
                ErrorOr.ErrorOr<PlayBackCommand> error = ErrorOr.Error.Validation(description: "A checkpoint command is required.");
                return error.ToHttpResult();
            }

            var result = await mediator.Send(
                new SavePlayBackCheckpointCommand(
                    currentUser.RequiredId,
                    command.Value.Metadata,
                    (CheckpointPlayBackOperation)command.Value.Operation),
                cancellationToken);

            return result.ToHttpResult();
        }
    }
}
