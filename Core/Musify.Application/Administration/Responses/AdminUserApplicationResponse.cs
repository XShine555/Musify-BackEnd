using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration.Responses
{
    public record AdminUserApplicationResponse(
        long Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        UserRole Role,
        DateTime CreatedAt,
        DateTime UpdatedAt)
    {
        public static AdminUserApplicationResponse FromEntity(User user) =>
            new AdminUserApplicationResponse(
                user.Id,
                user.Name,
                user.FirstName,
                user.SecondName,
                user.ProfilePictureUrl,
                user.Role,
                user.CreatedAt,
                user.UpdatedAt);
    }
}
