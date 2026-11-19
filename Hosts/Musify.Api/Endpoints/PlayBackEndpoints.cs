using Mediator;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Api.Extensions;
using Musify.Api.PlayBack;
using Musify.Application.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;

namespace Musify.Api.Endpoints
{
    public static class PlayBackEndpoints
    {
        public static IEndpointRouteBuilder MapPlayBackEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/playback")
                .WithTags("PlayBack")
                .RequireAuthorization();

            group.MapGet("/queue", GetQueue)
                .WithName("GetPlayBackQueue")
                .Produces<PlayBackSnapshotResponse>();

            group.MapPost("/queue/commands", ExecuteCommand)
                .WithName("ExecutePlayBackCommand")
                .Accepts<PlayBackCommandRequest>("application/json")
                .Produces<PlayBackSnapshotResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/queue/checkpoint", SaveCheckpoint)
                .WithName("SavePlayBackCheckpoint")
                .Accepts<PlayBackCommandRequest>("application/json")
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status409Conflict);

            group.MapGet("/devices", GetDevices)
                .WithName("GetPlayBackDevices")
                .WithSummary("Get The Online Playback Devices Of The Current User.")
                .WithDescription("Lists devices whose presence heartbeat is within the configured window, with the session's active device flagged.")
                .Produces<IReadOnlyList<PlayBackDeviceResponse>>();

            app.MapHub<PlayBackHub>("/playback/hub")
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

        static async Task<IResult> GetDevices(
            IMediator mediator,
            CurrentUser currentUser,
            CancellationToken cancellationToken)
        {
            var devices = await mediator.Send(
                new GetPlayBackDevicesQuery(currentUser.RequiredId),
                cancellationToken);

            return Results.Ok(devices.Select(PlayBackResponseMapper.ToResponse).ToArray());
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

            if (result.IsError)
                return result.ToHttpResult();

            return Results.Ok(PlayBackResponseMapper.ToResponse(result.Value));
        }

        static async Task<IResult> SaveCheckpoint(
            IMediator mediator,
            CurrentUser currentUser,
            HttpRequest request,
            CancellationToken cancellationToken)
        {
            var command = await PlayBackCommandReader.ReadAsync(request, cancellationToken);
            if (command.IsError)
                return command.ToHttpResult();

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
