namespace Musify.Api.DataTransferObjects.Users
{
    public sealed record UserSummaryResponse(
        string Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        bool IsFollowedByViewer);
}
