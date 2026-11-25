namespace Musify.Api.DataTransferObjects.CoAuthors
{
    public sealed record CoAuthorMembersResponse(IReadOnlyList<CoAuthorMemberResponse> Items);
}
