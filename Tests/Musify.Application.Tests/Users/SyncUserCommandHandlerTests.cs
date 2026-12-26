using Microsoft.EntityFrameworkCore;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Users;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Users
{
    public sealed class SyncUserCommandHandlerTests : HandlerTestBase
    {
        SyncUserCommandHandler CreateHandler() => new SyncUserCommandHandler(Database, NoOpLogger<SyncUserCommandHandler>());

        [Fact]
        public async Task Handle_UnknownUser_ProvisionsIt()
        {
            var command = new SyncUserCommand(1, "Jane Doe", "Jane", "Doe", "https://avatar.example/jane.png", UserRole.Listener, HasIdentityProfile: true);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.Users.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Jane Doe", stored.Name);
            Assert.Equal("https://avatar.example/jane.png", stored.ProfilePictureUrl);
        }

        [Fact]
        public async Task Handle_OverlongProfileValues_AreTruncatedOrDropped()
        {
            var longName = new string('a', UserFieldLimits.NameMaxLength + 10);
            var longUrl = "https://avatar.example/" + new string('b', UserFieldLimits.ProfilePictureUrlMaxLength);
            var command = new SyncUserCommand(1, longName, longName, longName, longUrl, UserRole.Listener, HasIdentityProfile: true);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.Users.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(UserFieldLimits.NameMaxLength, stored.Name.Length);
            Assert.Equal(UserFieldLimits.NameMaxLength, stored.NormalizedName.Length);
            Assert.Equal(UserFieldLimits.NameMaxLength, stored.FirstName?.Length);
            Assert.Equal(UserFieldLimits.NameMaxLength, stored.SecondName?.Length);
            Assert.Null(stored.ProfilePictureUrl);
        }

        [Fact]
        public async Task Handle_ExistingUser_UpdatesProfileFields()
        {
            var user = TestEntities.User(1, "Old Name", profilePictureUrl: null);
            await SeedAsync(user);

            var command = new SyncUserCommand(1, "New Name", "New", "Name", "https://avatar.example/new.png", UserRole.Listener, HasIdentityProfile: true);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.Users.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("New Name", stored.Name);
            Assert.Equal("NEW NAME", stored.NormalizedName);
            Assert.Equal("https://avatar.example/new.png", stored.ProfilePictureUrl);
        }

        [Fact]
        public async Task Handle_UnknownUser_StoresTheRole()
        {
            var command = new SyncUserCommand(1, "Jane Doe", null, null, null, UserRole.Administrator, HasIdentityProfile: true);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.Users.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(UserRole.Administrator, stored.Role);
        }

        [Theory]
        [InlineData(UserRole.Unknown, UserRole.Administrator)]
        [InlineData(UserRole.Administrator, UserRole.Listener)]
        public async Task Handle_ExistingUser_ReplacesTheRole(UserRole currentRole, UserRole syncedRole)
        {
            var user = TestEntities.User(1, "Jane Doe");
            user.Role = currentRole;
            await SeedAsync(user);

            var command = new SyncUserCommand(1, "Jane Doe", "Test", "User", null, syncedRole, HasIdentityProfile: true);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.Users.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(syncedRole, stored.Role);
        }

        [Fact]
        public async Task Handle_ExistingUserWithoutIdentityProfile_KeepsTheProfileAndUpdatesTheRole()
        {
            await SeedAsync(TestEntities.User(1, "Jane Doe", profilePictureUrl: "https://avatar.example/jane.png"));

            var command = new SyncUserCommand(1, "1", null, null, null, UserRole.Administrator, HasIdentityProfile: false);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.Users.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Jane Doe", stored.Name);
            Assert.Equal("JANE DOE", stored.NormalizedName);
            Assert.Equal("https://avatar.example/jane.png", stored.ProfilePictureUrl);
            Assert.Equal(UserRole.Administrator, stored.Role);
        }

        [Fact]
        public async Task Handle_UnknownUserWithoutIdentityProfile_ProvisionsItWithTheFallbackName()
        {
            var command = new SyncUserCommand(1, "1", null, null, null, UserRole.Listener, HasIdentityProfile: false);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.Users.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("1", stored.Name);
        }

        [Fact]
        public async Task Handle_UserProvisionedConcurrently_SucceedsAndKeepsOneUser()
        {
            StoreBeforeNextSave(TestEntities.User(1, "First Request"));
            var command = new SyncUserCommand(1, "Second Request", null, null, null, UserRole.Listener, HasIdentityProfile: true);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.Users.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("First Request", stored.Name);
        }
    }
}
