using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Users
{
    public union SyncUserResult(Success);

    /// <param name="HasIdentityProfile">
    /// False when the identity provider did not return the profile. The profile values are then only good enough
    /// to create a missing user, and never replace the ones already stored.
    /// </param>
    public record SyncUserCommand(
        long Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        UserRole Role,
        bool HasIdentityProfile)
        : ICommand<SyncUserResult>;

    public class SyncUserCommandHandler(IDatabase database, ILogger<SyncUserCommandHandler> logger)
        : ICommandHandler<SyncUserCommand, SyncUserResult>
    {
        public async ValueTask<SyncUserResult> Handle(SyncUserCommand request, CancellationToken cancellationToken)
        {
            var name = Truncate(request.Name, UserFieldLimits.NameMaxLength);
            var normalizedName = Truncate(name.ToUpperInvariant(), UserFieldLimits.NameMaxLength);
            var firstName = TruncateOptional(request.FirstName, UserFieldLimits.NameMaxLength);
            var secondName = TruncateOptional(request.SecondName, UserFieldLimits.NameMaxLength);
            var profilePictureUrl = LimitProfilePictureUrl(request.ProfilePictureUrl);

            var user = await database.Users
                .SingleOrDefaultAsync(u => u.Id == request.Id, cancellationToken);

            if (user == null)
            {
                var newUser = new User
                {
                    Id = request.Id,
                    Name = name,
                    NormalizedName = normalizedName,
                    FirstName = firstName,
                    SecondName = secondName,
                    ProfilePictureUrl = profilePictureUrl,
                    Role = request.Role
                };

                await database.Users.AddAsync(newUser, cancellationToken);

                try
                {
                    await database.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException exception) when (database.IsUniqueConstraintViolation(exception))
                {
                    database.Users.Entry(newUser).State = EntityState.Detached;
                    logger.LogInformation("User {UserId} was provisioned concurrently by another request", request.Id);
                    return new Success();
                }

                logger.LogInformation("Provisioned user {UserId}", request.Id);

                return new Success();
            }

            if (request.HasIdentityProfile)
            {
                user.Name = name;
                user.NormalizedName = normalizedName;
                user.FirstName = firstName;
                user.SecondName = secondName;
                user.ProfilePictureUrl = profilePictureUrl;
            }

            user.Role = request.Role;

            var written = await database.SaveChangesAsync(cancellationToken);
            if (written > 0)
                logger.LogInformation("Synced profile for user {UserId}", request.Id);

            return new Success();
        }

        static string Truncate(string value, int maxLength)
        {
            if (value.Length <= maxLength)
                return value;

            return value[..maxLength];
        }

        static string? TruncateOptional(string? value, int maxLength)
        {
            if (value == null)
                return null;

            return Truncate(value, maxLength);
        }

        static string? LimitProfilePictureUrl(string? profilePictureUrl)
        {
            if (profilePictureUrl == null)
                return null;

            if (profilePictureUrl.Length > UserFieldLimits.ProfilePictureUrlMaxLength)
                return null;

            return profilePictureUrl;
        }
    }
}
