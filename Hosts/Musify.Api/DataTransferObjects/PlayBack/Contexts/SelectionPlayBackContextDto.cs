namespace Musify.Api.DataTransferObjects.PlayBack.Contexts
{
    public sealed record SelectionPlayBackContextDto(IReadOnlyList<Guid> TrackIds) : PlayBackContextDto;
}
