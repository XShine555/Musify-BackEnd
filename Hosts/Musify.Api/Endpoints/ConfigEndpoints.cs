using Mediator;
using Musify.Application.Configuration;
using Musify.Application.Configuration.Responses;

namespace Musify.Api.Endpoints
{
    public static class ConfigEndpoints
    {
        public static IEndpointRouteBuilder MapConfigEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/config")
                .WithTags("Config");

            group.MapGet("/playback", GetPlayBackPublicConfig)
                .WithName("GetPlayBackPublicConfig")
                .WithSummary("Get The Public PlayBack Configuration (Whether Anonymous Listening Is Allowed). Works Anonymously.")
                .Produces<PlayBackPublicConfigResponse>();

            return app;
        }

        static async Task<PlayBackPublicConfigResponse> GetPlayBackPublicConfig(
            IMediator mediator,
            CancellationToken cancellationToken)
        {
            return await mediator.Send(new GetPlayBackPublicConfigQuery(), cancellationToken);
        }
    }
}
