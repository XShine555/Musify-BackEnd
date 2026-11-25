using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Administration
{
    public sealed class AdminChangePlayListCommandHandlerTests : HandlerTestBase
    {
        AdminChangePlayListCommandHandler CreateHandler() => new AdminChangePlayListCommandHandler(
            Database,
            new AdminActivityRecorder(Database, TestClock.Create()),
            TestClock.Create(),
            NoOpLogger<AdminChangePlayListCommandHandler>());

        static AdminChangePlayListCommand Command(
            long actorUserId,
            Guid playListId,
            long ownerUserId,
            IReadOnlyList<Guid> trackIds,
            string reason = "Moderation") =>
            new AdminChangePlayListCommand(
                actorUserId, playListId, ownerUserId, "  New Name  ", "  New description  ",
                PlaylistVisibility.Public, trackIds, reason);

        [Fact]
        public async Task Handle_OwnerChanged_RecordsUpdateAndOwnerTransfer()
        {
            var owner = TestEntities.User(1, "owner");
            var newOwner = TestEntities.User(2, "new-owner");
            var administrator = TestEntities.User(3, "administrator");
            var playList = TestEntities.PlayList(owner.Id, "Old Name");
            await SeedAsync(owner, newOwner, administrator, playList);

            var result = await CreateHandler().Handle(
                Command(administrator.Id, playList.Id, newOwner.Id, []),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<AdminPlayListApplicationResponse>();
            Assert.Equal(newOwner.Id, response.OwnerUserId);
            Assert.Equal("new-owner", response.OwnerName);
            Assert.Equal("New Name", response.Name);
            Assert.Equal("New description", response.Description);
            Assert.Equal(PlaylistVisibility.Public, response.Visibility);

            Database.ChangeTracker.Clear();
            var stored = await Database.PlayLists.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(newOwner.Id, stored.UserId);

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
            var playList = TestEntities.PlayList(owner.Id, "Old Name");
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(
                Command(owner.Id, playList.Id, owner.Id, []),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(AdminChange.Updated, activity.Change);
            Assert.Equal(AdminResourceKind.PlayList, activity.ResourceKind);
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
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(
                owner,
                newOwner,
                remaining,
                administrator,
                playList,
                TestEntities.PlayListCoAuthor(playList, newOwner, owner, status),
                TestEntities.PlayListCoAuthor(playList, remaining, owner));

            var result = await CreateHandler().Handle(
                Command(administrator.Id, playList.Id, newOwner.Id, []),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<AdminPlayListApplicationResponse>();
            Assert.Equal(remaining.Id, Assert.Single(response.CoAuthors).UserId);
            Database.ChangeTracker.Clear();
            var stored = await Database.PlayListCoAuthors.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(remaining.Id, stored.UserId);
        }

        [Fact]
        public async Task Handle_TrackList_ReplacesTracksKeepingTheGivenOrder()
        {
            var owner = TestEntities.User(1, "owner");
            var otherUser = TestEntities.User(2, "other");
            var first = TestEntities.Track(owner, "First");
            var second = TestEntities.Track(owner, "Second");
            var foreign = TestEntities.Track(otherUser, "Foreign");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, otherUser, first, second, foreign, playList);
            await SeedAsync(
                new PlayListHasTrack { PlayListId = playList.Id, TrackId = first.Id, Position = 0, AddedAt = TestClock.Now },
                new PlayListHasTrack { PlayListId = playList.Id, TrackId = second.Id, Position = 1, AddedAt = TestClock.Now });

            var result = await CreateHandler().Handle(
                Command(owner.Id, playList.Id, owner.Id, [foreign.Id, second.Id]),
                TestContext.Current.CancellationToken);

            Assert.Equal(2, result.AssertSuccess<AdminPlayListApplicationResponse>().TrackCount);
            Database.ChangeTracker.Clear();
            var links = await Database.PlayListHasTracks
                .OrderBy(link => link.Position)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal([foreign.Id, second.Id], links.Select(link => link.TrackId));
            Assert.Equal([0, 1], links.Select(link => link.Position));
        }

        [Fact]
        public async Task Handle_UnknownTrack_ReturnsValidationFailedAndChangesNothing()
        {
            var owner = TestEntities.User(1, "owner");
            var playList = TestEntities.PlayList(owner.Id, "Old Name");
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(
                Command(owner.Id, playList.Id, owner.Id, [Guid.NewGuid()]),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
            Assert.Empty(await Database.AdminActivities.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_DuplicatedTracks_ReturnsValidationFailed()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, track, playList);

            var result = await CreateHandler().Handle(
                Command(owner.Id, playList.Id, owner.Id, [track.Id, track.Id]),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
        }

        [Fact]
        public async Task Handle_UnknownOwner_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(
                Command(owner.Id, playList.Id, 999, []),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }

        [Fact]
        public async Task Handle_PlayListMissing_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            await SeedAsync(owner);

            var result = await CreateHandler().Handle(
                Command(owner.Id, Guid.NewGuid(), owner.Id, []),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }

        [Fact]
        public async Task Handle_BlankReason_ReturnsValidationFailed()
        {
            var owner = TestEntities.User(1, "owner");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(
                Command(owner.Id, playList.Id, owner.Id, [], reason: " "),
                TestContext.Current.CancellationToken);

            var error = result.AssertError<ValidationFailed>();
            Assert.Contains(error.Issues, issue => issue.Key == AdminReason.Key);
        }

        [Fact]
        public async Task Handle_PlayListBeingRemoved_ReturnsConflict()
        {
            var owner = TestEntities.User(1, "owner");
            var playList = TestEntities.PlayList(owner.Id, lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(
                Command(owner.Id, playList.Id, owner.Id, []),
                TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
        }
    }
}
