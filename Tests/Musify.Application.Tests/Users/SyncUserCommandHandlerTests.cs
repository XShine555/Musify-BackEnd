using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Users;
using Musify.Domain.Entities.Users;
using Xunit;

namespace Musify.Application.Tests.Users
{
    public sealed class SyncUserCommandHandlerTests : HandlerTestBase
    {
        SyncUserCommandHandler CreateHandler() => new SyncUserCommandHandler(Database, NoOpLogger<SyncUserCommandHandler>());

        [Fact]
        public async Task Handle_UnknownUser_ProvisionsIt()
        {
            var command = new SyncUserCommand(1, "Jane Doe", "Jane", "Doe", "https://avatar.example/jane.png");

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await Database.Users.FindAsync([1L], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal("Jane Doe", stored.Name);
            Assert.Equal("https://avatar.example/jane.png", stored.ProfilePictureUrl);
        }

        [Fact]
        public async Task Handle_OverlongProfileValues_AreTruncatedOrDropped()
        {
            var longName = new string('a', UserFieldLimits.NameMaxLength + 10);
            var longUrl = "https://avatar.example/" + new string('b', UserFieldLimits.ProfilePictureUrlMaxLength);
            var command = new SyncUserCommand(1, longName, longName, longName, longUrl);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await Database.Users.FindAsync([1L], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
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

            var command = new SyncUserCommand(1, "New Name", "New", "Name", "https://avatar.example/new.png");

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await Database.Users.FindAsync([1L], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal("New Name", stored.Name);
            Assert.Equal("NEW NAME", stored.NormalizedName);
            Assert.Equal("https://avatar.example/new.png", stored.ProfilePictureUrl);
        }
    }
}
