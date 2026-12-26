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
                administrator.Id, track.Id, owner.Id, "  New Title  ", [Genre.Rock, Genre.Indie], IsExplicit: null, "  Fixing the title  ");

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

        [Theory]
        [InlineData(true, null, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, true)]
        public async Task Handle_ExplicitFlag_ChangesOnlyWhenItIsSent(bool current, bool? requested, bool expected)
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner, "Title", isExplicit: current);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(owner.Id, track.Id, owner.Id, "Title", [Genre.Pop], requested, "Rating"),
                TestContext.Current.CancellationToken);

            Assert.Equal(expected, result.AssertSuccess<AdminTrackApplicationResponse>().IsExplicit);
            Database.ChangeTracker.Clear();
            var stored = await Database.Tracks.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(expected, stored.IsExplicit);
        }

        [Fact]
        public async Task Handle_OwnerChanged_TransfersTheTrackAndRecordsTheTransfer()
        {
            var owner = TestEntities.User(1, "owner");
            var newOwner = TestEntities.User(2, "new-owner");
            var administrator = TestEntities.User(3, "administrator");
            var track = TestEntities.Track(owner, "Title", tags: [Genre.Pop]);
            await SeedAsync(owner, newOwner, administrator, track);

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(
                    administrator.Id, track.Id, newOwner.Id, "Title", [Genre.Pop], IsExplicit: null, "Transfer"),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<AdminTrackApplicationResponse>();
            Assert.Equal(newOwner.Id, response.OwnerUserId);
            Assert.Equal("new-owner", response.OwnerName);

            Database.ChangeTracker.Clear();
            var stored = await Database.Tracks.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(newOwner.Id, stored.OwnerUserId);
            Assert.True(await Database.UserHasTracks.AnyAsync(
                item => item.UserId == newOwner.Id && item.TrackId == track.Id,
                TestContext.Current.CancellationToken));

            var changes = await Database.AdminActivities
                .Select(activity => activity.Change)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(2, changes.Count);
            Assert.Contains(AdminChange.Updated, changes);
            Assert.Contains(AdminChange.OwnerTransferred, changes);
        }

        [Fact]
        public async Task Handle_OwnerUnchanged_RecordsOnlyTheUpdate()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(owner.Id, track.Id, owner.Id, "Title", [Genre.Pop], IsExplicit: null, "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(AdminChange.Updated, activity.Change);
        }

        [Theory]
        [InlineData(CoAuthorStatus.Accepted)]
        [InlineData(CoAuthorStatus.Pending)]
        public async Task Handle_OwnerTransferredToACoAuthorOrInvitee_DeletesThatRowAndKeepsTheOthers(
            CoAuthorStatus status)
        {
            var owner = TestEntities.User(1, "owner");
            var newOwner = TestEntities.User(2, "new-owner");
            var remaining = TestEntities.User(3, "remaining");
            var administrator = TestEntities.User(4, "administrator");
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                newOwner,
                remaining,
                administrator,
                track,
                TestEntities.TrackCoAuthor(track, newOwner, owner, status),
                TestEntities.TrackCoAuthor(track, remaining, owner));

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(
                    administrator.Id, track.Id, newOwner.Id, "Title", [Genre.Pop], IsExplicit: null, "Transfer"),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<AdminTrackApplicationResponse>();
            Assert.Equal(remaining.Id, Assert.Single(response.CoAuthors).UserId);
            Database.ChangeTracker.Clear();
            var stored = await Database.TrackCoAuthors.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(remaining.Id, stored.UserId);
        }

        [Fact]
        public async Task Handle_NewOwnerMissing_ReturnsNotFoundAndChangesNothing()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner, "Old Title");
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(owner.Id, track.Id, 999, "New Title", [Genre.Pop], IsExplicit: null, "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
            Database.ChangeTracker.Clear();
            var stored = await Database.Tracks.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(owner.Id, stored.OwnerUserId);
            Assert.Equal("Old Title", stored.Title);
            Assert.Empty(await Database.AdminActivities.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFoundWithoutActivity()
        {
            var administrator = TestEntities.User(2, "administrator");
            await SeedAsync(administrator);

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(administrator.Id, Guid.NewGuid(), administrator.Id, "Title", [Genre.Pop], IsExplicit: null, "Reason"),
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
                new AdminChangeTrackCommand(owner.Id, track.Id, owner.Id, "New Title", [Genre.Pop], IsExplicit: null, reason),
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
                new AdminChangeTrackCommand(owner.Id, track.Id, owner.Id, "Title", [Genre.Classical, Genre.Metal], IsExplicit: null, "Reason"),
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
                new AdminChangeTrackCommand(owner.Id, track.Id, owner.Id, "Title", [Genre.Pop], IsExplicit: null, "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
        }

        [Fact]
        public async Task Handle_NewOwnerGetsTheTrackConcurrently_ReturnsConflict()
        {
            var owner = TestEntities.User(1, "owner");
            var newOwner = TestEntities.User(2, "new-owner");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, newOwner, track);

            Database.SavingChanges += (_, _) => Database.Database.ExecuteSql($"""
                INSERT INTO "UserHasTrack" ("Id", "UserId", "TrackId") VALUES ({Guid.NewGuid()}, {newOwner.Id}, {track.Id})
                """);

            var result = await CreateHandler().Handle(
                new AdminChangeTrackCommand(owner.Id, track.Id, newOwner.Id, "Title", [Genre.Pop], IsExplicit: null, "Transfer"),
                TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
        }
    }
}
