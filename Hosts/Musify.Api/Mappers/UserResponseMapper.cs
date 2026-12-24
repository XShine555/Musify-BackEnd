using System.Globalization;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.DataTransferObjects.Users;
using Musify.Application.Shared;
using Musify.Application.Users.Responses;
using UserProfileDto = Musify.Api.DataTransferObjects.Users.UserProfileResponse;
using UserProfileResult = Musify.Application.Users.Responses.UserProfileResponse;
using UserSummaryDto = Musify.Api.DataTransferObjects.Users.UserSummaryResponse;
using UserSummaryResult = Musify.Application.Users.Responses.UserSummaryResponse;

namespace Musify.Api.Mappers
{
    public static class UserResponseMapper
    {
        public static UserResponse ToResponse(UserApplicationResponse value) => new UserResponse(
            value.Id.ToString(CultureInfo.InvariantCulture), value.Name, value.FirstName, value.SecondName,
            value.ProfilePictureUrl, value.CreatedAt, value.UpdatedAt);

        public static UserSummaryDto ToResponse(UserSummaryResult value) => new UserSummaryDto(
            value.Id.ToString(CultureInfo.InvariantCulture), value.Name, value.FirstName, value.SecondName,
            value.ProfilePictureUrl, value.FollowersCount, value.IsFollowedByViewer);

        public static UserProfileDto ToResponse(UserProfileResult value) => new UserProfileDto(
            value.Id.ToString(CultureInfo.InvariantCulture), value.Name, value.FirstName, value.SecondName,
            value.ProfilePictureUrl, value.CreatedAt, value.FollowersCount, value.FollowingCount,
            value.IsFollowing, value.CanViewFollowers);

        public static PageResponse<UserSummaryDto> ToResponse(PaginatedResponse<UserSummaryResult> value) =>
            PageResponse<UserSummaryDto>.FromApplication(value, ToResponse);
    }
}
