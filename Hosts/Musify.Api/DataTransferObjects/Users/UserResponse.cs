namespace Musify.Api.DataTransferObjects.Users
{
    public sealed record UserResponse(
        string Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        DateTime CreatedAt,
        DateTime UpdatedAt);
}
