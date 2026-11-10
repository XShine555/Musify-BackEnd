using System.Globalization;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.DataTransferObjects.Users;
using Musify.Application.Shared;
using Musify.Application.Users.Responses;
using UserProfileResult = Musify.Application.Users.Responses.UserProfileResponse;
using UserSummaryResult = Musify.Application.Users.Responses.UserSummaryResponse;
using UserProfileDto = Musify.Api.DataTransferObjects.Users.UserProfileResponse;
using UserSummaryDto = Musify.Api.DataTransferObjects.Users.UserSummaryResponse;

namespace Musify.Api.Mappers
{
    public static class UserResponseMapper
    {
        public static UserResponse ToResponse(UserApplicationResponse value) => new(
            value.Id.ToString(CultureInfo.InvariantCulture), value.Name, value.FirstName, value.SecondName,
            value.ProfilePictureUrl, value.CreatedAt, value.UpdatedAt);

        public static UserSummaryDto ToResponse(UserSummaryResult value) => new(
            value.Id.ToString(CultureInfo.InvariantCulture), value.Name, value.FirstName, value.SecondName,
            value.ProfilePictureUrl, value.IsFollowedByViewer);

        public static UserProfileDto ToResponse(UserProfileResult value) => new(
            value.Id.ToString(CultureInfo.InvariantCulture), value.Name, value.FirstName, value.SecondName,
            value.ProfilePictureUrl, value.CreatedAt, value.FollowersCount, value.FollowingCount,
            value.IsFollowing, value.CanViewFollowers);

        public static PageResponse<UserSummaryDto> ToResponse(PaginatedResponse<UserSummaryResult> value) =>
            PageResponse<UserSummaryDto>.FromApplication(value, ToResponse);
    }
}
