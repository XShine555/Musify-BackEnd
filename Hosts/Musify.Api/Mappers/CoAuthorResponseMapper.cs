using System.Globalization;
using Musify.Api.DataTransferObjects.CoAuthors;
using Musify.Application.Shared;

namespace Musify.Api.Mappers
{
    public static class CoAuthorResponseMapper
    {
        public static CoAuthorResponse ToResponse(CoAuthorApplicationResponse value) =>
            new CoAuthorResponse(value.UserId.ToString(CultureInfo.InvariantCulture), value.Name);

        public static IReadOnlyList<CoAuthorResponse> ToResponse(IEnumerable<CoAuthorApplicationResponse> value) =>
            value.Select(ToResponse).ToArray();

        public static CoAuthorMemberResponse ToResponse(CoAuthorMemberApplicationResponse value) =>
            new CoAuthorMemberResponse(
                value.UserId.ToString(CultureInfo.InvariantCulture),
                value.Name,
                value.Status,
                value.InvitedByUserId.ToString(CultureInfo.InvariantCulture),
                value.InvitedAt,
                value.AcceptedAt);

        public static CoAuthorMembersResponse ToResponse(CoAuthorMembersApplicationResponse value) =>
            new CoAuthorMembersResponse(value.Items.Select(ToResponse).ToArray());
    }
}
