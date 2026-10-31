using Musify.Api.Authentication;
using Musify.Api.Extensions;
using Musify.Api.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;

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

            group.MapGet("/Events", PlayBackEventStream.WriteAsync)
                .WithName("GetPlayBackEvents")
                .Produces(StatusCodes.Status200OK, contentType: "text/event-stream");

            return app;
        }

        static async Task<IResult> GetQueue(
            PlayBackService playbackService,
            CurrentUser currentUser,
            CancellationToken cancellationToken)
        {
            var snapshot = await playbackService.GetAsync(currentUser.RequiredId, cancellationToken);

            return Results.Ok(snapshot);
        }

        static async Task<IResult> ExecuteCommand(
            PlayBackService playbackService,
            CurrentUser currentUser,
            HttpRequest request,
            CancellationToken cancellationToken)
        {
            var command = await PlayBackCommandReader.ReadAsync(request, cancellationToken);

            if (command.IsError) return command.ToHttpResult();

            var result = await playbackService.ExecuteAsync(currentUser.RequiredId, command.Value, cancellationToken);

            return result.ToHttpResult();
        }
    }
}
