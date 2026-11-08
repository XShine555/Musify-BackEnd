using Musify.Api.Authentication;
using Musify.Api.Extensions;
using Musify.Api.PlayBack;
using Mediator;
using Musify.Application.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Responses;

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
                .Produces<PlayBackSnapshot>();

            group.MapPost("/Queue/Commands", ExecuteCommand)
                .WithName("ExecutePlayBackCommand")
                .Accepts<PlayBackCommand>("application/json")
                .Produces<PlayBackSnapshot>()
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
                new GetPlayBackSnapshotQuery(currentUser.RequiredId),
                cancellationToken);

            return Results.Ok(snapshot);
        }

        static async Task<IResult> ExecuteCommand(
            IMediator mediator,
            CurrentUser currentUser,
            HttpRequest request,
            CancellationToken cancellationToken)
        {
            var command = await PlayBackCommandReader.ReadAsync(request, cancellationToken);

            if (command.IsError) return command.ToHttpResult();

            var result = await mediator.Send(
                new ExecutePlayBackCommand(currentUser.RequiredId, command.Value),
                cancellationToken);

            return result.ToHttpResult();
        }
    }
}
