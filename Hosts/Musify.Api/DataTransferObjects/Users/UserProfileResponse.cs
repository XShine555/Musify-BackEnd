namespace Musify.Api.DataTransferObjects.Users
{
    public sealed record UserProfileResponse(
        string Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        DateTime CreatedAt,
        int FollowersCount,
        int FollowingCount,
        bool IsFollowing,
        bool CanViewFollowers);
}
