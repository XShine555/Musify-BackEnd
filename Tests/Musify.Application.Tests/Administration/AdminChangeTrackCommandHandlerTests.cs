using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Administration
{
    public sealed class AdminChangeTrackCommandHandlerTests : HandlerTestBase
    {
        AdminChangeTrackCommandHandler CreateHandler() => new AdminChangeTrackCommandHandler(
            Database,
            new AdminActivityRecorder(Database, TestClock.Create()),
            NoOpLogger<AdminChangeTrackCommandHandler>());

        [Fact]
        public async Task Handle_ValidRequest_ChangesTrackAndRecordsActivity()
        {
            var owner = TestEntities.User(1, "owner");
            var administrator = TestEntities.User(2, "administrator");
            var track = TestEntities.Track(owner, "Old Title", tags: [Genre.Pop]);
            await SeedAsync(owner, administrator, track);

            var command = new AdminChangeTrackCommand(
                administrator.Id, track.Id, "  New Title  ", [Genre.Rock, Genre.Indie], "  Fixing the title  ");

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<AdminTrackApplicationResponse>();
            Assert.Equal("New Title", response.Title);
            Assert.Equal(owner.Id, response.OwnerUserId);
            Assert.Equal([Genre.Rock, Genre.Indie], response.Tags.Order());

            Database.ChangeTracker.Clear();
            var stored = await Database.Tracks.Include(item => item.Tags)
                .SingleAsync(item => item.Id == track.Id, TestContext.Current.CancellationToken);
            Assert.Equal("NEW TITLE", stored.NormalizedTitle);
            Assert.Equal(2, stored.Tags.Count);

            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(administrator.Id, activity.ActorUserId);
            Assert.Equal(AdminResourceKind.Track, activity.ResourceKind);
            Assert.Equal(track.Id, activity.ResourceId);
            Assert.Equal("New Title", activity.ResourceName);
            Assert.Equal(AdminChange.Updated, activity.Change);
            Assert.Equal("Fixing the title", activity.Reason);
            Assert.Equal(TestClock.Now, activity.OccurredAt);
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFoundWithoutActivity()
        {
            var administrator = TestEntities.User(2, "administrator");
            await SeedAsync(administrator);

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(administrator.Id, Guid.NewGuid(), "Title", [Genre.Pop], "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
            Assert.Empty(await Database.AdminActivities.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Handle_BlankReason_ReturnsValidationFailedAndChangesNothing(string reason)
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner, "Old Title");
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(owner.Id, track.Id, "New Title", [Genre.Pop], reason),
                TestContext.Current.CancellationToken);

            var error = result.AssertError<ValidationFailed>();
            Assert.Contains(error.Issues, issue => issue.Key == AdminReason.Key);
            Database.ChangeTracker.Clear();
            var stored = await Database.Tracks.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Old Title", stored.Title);
            Assert.Empty(await Database.AdminActivities.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_IncompatibleGenres_ReturnsValidationFailed()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(owner.Id, track.Id, "Title", [Genre.Classical, Genre.Metal], "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
        }

        [Fact]
        public async Task Handle_TrackBeingRemoved_ReturnsConflict()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner, lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(owner.Id, track.Id, "Title", [Genre.Pop], "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
        }
    }
}
