using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Shared
{
    public record CoAuthorMemberApplicationResponse(
        long UserId,
        string Name,
        CoAuthorStatus Status,
        long InvitedByUserId,
        DateTime InvitedAt,
        DateTime? AcceptedAt)
    {
        public static CoAuthorMemberApplicationResponse FromEntity(TrackCoAuthor coAuthor) =>
            new CoAuthorMemberApplicationResponse(
                coAuthor.UserId,
                coAuthor.User.Name,
                coAuthor.Status,
                coAuthor.InvitedByUserId,
                coAuthor.InvitedAt,
                coAuthor.AcceptedAt);

        public static CoAuthorMemberApplicationResponse FromEntity(PlayListCoAuthor coAuthor) =>
            new CoAuthorMemberApplicationResponse(
                coAuthor.UserId,
                coAuthor.User.Name,
                coAuthor.Status,
                coAuthor.InvitedByUserId,
                coAuthor.InvitedAt,
                coAuthor.AcceptedAt);
    }
}
