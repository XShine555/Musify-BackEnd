using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.CoAuthors
{
    public sealed record CoAuthorMemberResponse(
        string UserId,
        string Name,
        CoAuthorStatus Status,
        string InvitedByUserId,
        DateTime InvitedAt,
        DateTime? AcceptedAt);
}
