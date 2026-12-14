using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Administration
{
    public sealed class AdminChangeAlbumCommandHandlerTests : HandlerTestBase
    {
        AdminChangeAlbumCommandHandler CreateHandler() => new AdminChangeAlbumCommandHandler(
            Database,
            new AdminActivityRecorder(Database, TestClock.Create()),
            TestClock.Create(),
            NoOpLogger<AdminChangeAlbumCommandHandler>());

        static AdminChangeAlbumCommand Command(
            long actorUserId,
            Guid albumId,
            long ownerUserId,
            IReadOnlyList<Guid> trackIds,
            string reason = "Moderation") =>
            new AdminChangeAlbumCommand(
                actorUserId, albumId, ownerUserId, "  New Title  ", "  New description  ", 2020, trackIds, reason);

        [Fact]
        public async Task Handle_ValidRequest_ChangesAlbumAndRecordsActivity()
        {
            var owner = TestEntities.User(1, "owner");
            var administrator = TestEntities.User(2, "administrator");
            var first = TestEntities.Track(owner, "First");
            var second = TestEntities.Track(owner, "Second");
            var album = TestEntities.Album(owner.Id, "Old Title");
            await SeedAsync(owner, administrator, first, second, album);
            await SeedAsync(
                new AlbumHasTrack { AlbumId = album.Id, TrackId = first.Id, TrackNumber = 1, AddedAt = TestClock.Now },
                new AlbumHasTrack { AlbumId = album.Id, TrackId = second.Id, TrackNumber = 2, AddedAt = TestClock.Now });

            var result = await CreateHandler().Handle(
                Command(administrator.Id, album.Id, owner.Id, [second.Id, first.Id]),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<AdminAlbumApplicationResponse>();
            Assert.Equal("New Title", response.Title);
            Assert.Equal("New description", response.Description);
            Assert.Equal(2020, response.ReleaseYear);
            Assert.Equal(2, response.TrackCount);

            Database.ChangeTracker.Clear();
            var links = await Database.AlbumHasTracks
                .OrderBy(link => link.TrackNumber)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal([second.Id, first.Id], links.Select(link => link.TrackId));
            Assert.Equal([1, 2], links.Select(link => link.TrackNumber));

            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(administrator.Id, activity.ActorUserId);
            Assert.Equal(AdminResourceKind.Album, activity.ResourceKind);
            Assert.Equal(AdminChange.Updated, activity.Change);
            Assert.Equal("New Title", activity.ResourceName);
        }

        [Fact]
        public async Task Handle_OwnerChangedWithTheNewOwnersTracks_TransfersTheAlbumAndRecordsTheTransfer()
        {
            var owner = TestEntities.User(1, "owner");
            var newOwner = TestEntities.User(2, "new-owner");
            var administrator = TestEntities.User(3, "administrator");
            var newOwnerTrack = TestEntities.Track(newOwner, "Track");
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, newOwner, administrator, newOwnerTrack, album);

            var result = await CreateHandler().Handle(
                Command(administrator.Id, album.Id, newOwner.Id, [newOwnerTrack.Id]),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<AdminAlbumApplicationResponse>();
            Assert.Equal(newOwner.Id, response.OwnerUserId);
            Assert.Equal("new-owner", response.OwnerName);

            Database.ChangeTracker.Clear();
            var stored = await Database.Albums.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(newOwner.Id, stored.OwnerUserId);

            var changes = await Database.AdminActivities
                .Select(activity => activity.Change)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(2, changes.Count);
            Assert.Contains(AdminChange.Updated, changes);
            Assert.Contains(AdminChange.OwnerTransferred, changes);
        }

        [Fact]
        public async Task Handle_OwnerChangedKeepingTheOldOwnersTracks_ReturnsValidationFailedAndChangesNothing()
        {
            var owner = TestEntities.User(1, "owner");
            var newOwner = TestEntities.User(2, "new-owner");
            var ownerTrack = TestEntities.Track(owner, "Track");
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, newOwner, ownerTrack, album);

            var result = await CreateHandler().Handle(
                Command(newOwner.Id, album.Id, newOwner.Id, [ownerTrack.Id]),
                TestContext.Current.CancellationToken);

            var error = result.AssertError<ValidationFailed>();
            Assert.Contains(error.Issues, issue => issue.Key == "TrackIds");
            Database.ChangeTracker.Clear();
            var stored = await Database.Albums.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(owner.Id, stored.OwnerUserId);
            Assert.Empty(await Database.AdminActivities.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_NewOwnerMissing_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, album);

            var result = await CreateHandler().Handle(
                Command(owner.Id, album.Id, 999, []),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
            Assert.Empty(await Database.AdminActivities.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_TrackOfAnotherUser_ReturnsValidationFailedAgainstTheAlbumOwner()
        {
            var owner = TestEntities.User(1, "owner");
            var administrator = TestEntities.User(2, "administrator");
            var administratorTrack = TestEntities.Track(administrator, "Administrator Track");
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, administrator, administratorTrack, album);

            var result = await CreateHandler().Handle(
                Command(administrator.Id, album.Id, owner.Id, [administratorTrack.Id]),
                TestContext.Current.CancellationToken);

            var error = result.AssertError<ValidationFailed>();
            Assert.Contains(error.Issues, issue => issue.Key == "TrackIds");
            Assert.Empty(await Database.AdminActivities.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_InactiveTrack_ReturnsValidationFailed()
        {
            var owner = TestEntities.User(1, "owner");
            var removing = TestEntities.Track(owner, lifeCycleStatus: LifeCycleStatus.Removing);
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, removing, album);

            var result = await CreateHandler().Handle(
                Command(owner.Id, album.Id, owner.Id, [removing.Id]),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
        }

        [Fact]
        public async Task Handle_AlbumMissing_ReturnsNotFound()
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
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, album);

            var result = await CreateHandler().Handle(
                Command(owner.Id, album.Id, owner.Id, [], reason: ""),
                TestContext.Current.CancellationToken);

            var error = result.AssertError<ValidationFailed>();
            Assert.Contains(error.Issues, issue => issue.Key == AdminReason.Key);
        }
    }
}
