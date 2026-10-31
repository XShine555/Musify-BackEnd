using Mediator;
using Musify.Application.Configuration.Responses;

namespace Musify.Application.Configuration
{

    public record GetPlayBackPublicConfigQuery : IQuery<PlayBackPublicConfigResponse>;

    public class GetPlayBackPublicConfigQueryHandler(PlayBackConfiguration playbackConfiguration)
        : IQueryHandler<GetPlayBackPublicConfigQuery, PlayBackPublicConfigResponse>
    {
        public ValueTask<PlayBackPublicConfigResponse> Handle(GetPlayBackPublicConfigQuery query, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new PlayBackPublicConfigResponse(
                playbackConfiguration.AllowAnonymousListening,
                playbackConfiguration.AnonymousFragmentSeconds));
    }
}
