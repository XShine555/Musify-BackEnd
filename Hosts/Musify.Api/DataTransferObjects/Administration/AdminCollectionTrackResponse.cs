namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminCollectionTrackResponse(
        Guid Id,
        string Title,
        string OwnerUserId,
        string OwnerName,
        double Duration);
}
