using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.PlayLists
{
    public record ChangePlayListRequest(
        string Name,
        string? Description,
        PlaylistVisibility Visibility);
}
