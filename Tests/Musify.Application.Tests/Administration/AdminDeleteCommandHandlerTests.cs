using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Administration
{
    public sealed class AdminDeleteCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        AdminActivityRecorder CreateRecorder() => new AdminActivityRecorder(Database, TestClock.Create());

        AdminDeleteTrackCommandHandler CreateTrackHandler() => new AdminDeleteTrackCommandHandler(
            Database, _eventBus, CreateRecorder(), NoOpLogger<AdminDeleteTrackCommandHandler>());

        AdminDeletePlayListCommandHandler CreatePlayListHandler() => new AdminDeletePlayListCommandHandler(
            Database, _eventBus, CreateRecorder(), NoOpLogger<AdminDeletePlayListCommandHandler>());

        AdminDeleteAlbumCommandHandler CreateAlbumHandler() => new AdminDeleteAlbumCommandHandler(
            Database, _eventBus, CreateRecorder(), NoOpLogger<AdminDeleteAlbumCommandHandler>());

        [Fact]
        public async Task DeleteTrack_ExistingTrack_MarksRemovingPublishesEventForTheOwnerAndRecordsActivity()
        {
            var owner = TestEntities.User(1, "owner");
            var administrator = TestEntities.User(2, "administrator");
            var track = TestEntities.Track(owner, "Doomed");
            await SeedAsync(owner, administrator, track);

            var result = await CreateTrackHandler().Handle(
                new AdminDeleteTrackCommand(administrator.Id, track.Id, "  Copyright claim  "),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<DeleteTrackEvent>(item => item.TrackId == track.Id && item.UserId == owner.Id),
                Arg.Any<CancellationToken>());
            Database.ChangeTracker.Clear();
            var stored = await Database.Tracks.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(LifeCycleStatus.Removing, stored.LifeCycleStatus);
            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(AdminChange.Deleted, activity.Change);
            Assert.Equal(AdminResourceKind.Track, activity.ResourceKind);
            Assert.Equal("Doomed", activity.ResourceName);
            Assert.Equal("Copyright claim", activity.Reason);
            Assert.Equal(administrator.Id, activity.ActorUserId);
        }

        [Fact]
        public async Task DeleteTrack_TrackMissing_ReturnsNotFound()
        {
            var result = await CreateTrackHandler().Handle(
                new AdminDeleteTrackCommand(1, Guid.NewGuid(), "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }

        [Fact]
        public async Task DeleteTrack_BlankReason_ReturnsValidationFailedWithoutPublishing()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateTrackHandler().Handle(
                new AdminDeleteTrackCommand(owner.Id, track.Id, " "),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<DeleteTrackEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task DeleteTrack_AlreadyRemoving_ReturnsConflictWithoutPublishing()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner, lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(owner, track);

            var result = await CreateTrackHandler().Handle(
                new AdminDeleteTrackCommand(owner.Id, track.Id, "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<DeleteTrackEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task DeleteTrack_PublishFails_ReturnsFailureWithoutActivity()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);
            _eventBus
                .PublishAsync(Arg.Any<DeleteTrackEvent>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException(new InvalidOperationException("Broker unavailable")));

            var result = await CreateTrackHandler().Handle(
                new AdminDeleteTrackCommand(owner.Id, track.Id, "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<Failure>();
            Assert.Empty(await Database.AdminActivities.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task DeletePlayList_ExistingPlayList_MarksRemovingPublishesEventForTheOwnerAndRecordsActivity()
        {
            var owner = TestEntities.User(1, "owner");
            var administrator = TestEntities.User(2, "administrator");
            var playList = TestEntities.PlayList(owner.Id, "Doomed");
            await SeedAsync(owner, administrator, playList);

            var result = await CreatePlayListHandler().Handle(
                new AdminDeletePlayListCommand(administrator.Id, playList.Id, "Abusive name"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<DeletePlayListEvent>(item => item.PlayListId == playList.Id && item.UserId == owner.Id),
                Arg.Any<CancellationToken>());
            Database.ChangeTracker.Clear();
            var stored = await Database.PlayLists.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(LifeCycleStatus.Removing, stored.LifeCycleStatus);
            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(AdminChange.Deleted, activity.Change);
            Assert.Equal(AdminResourceKind.PlayList, activity.ResourceKind);
            Assert.Equal("Doomed", activity.ResourceName);
        }

        [Fact]
        public async Task DeletePlayList_PlayListMissing_ReturnsNotFound()
        {
            var result = await CreatePlayListHandler().Handle(
                new AdminDeletePlayListCommand(1, Guid.NewGuid(), "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }

        [Fact]
        public async Task DeletePlayList_AlreadyRemoving_ReturnsConflict()
        {
            var owner = TestEntities.User(1, "owner");
            var playList = TestEntities.PlayList(owner.Id, lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(owner, playList);

            var result = await CreatePlayListHandler().Handle(
                new AdminDeletePlayListCommand(owner.Id, playList.Id, "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
        }

        [Fact]
        public async Task DeletePlayList_BlankReason_ReturnsValidationFailed()
        {
            var owner = TestEntities.User(1, "owner");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            var result = await CreatePlayListHandler().Handle(
                new AdminDeletePlayListCommand(owner.Id, playList.Id, ""),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
        }

        [Fact]
        public async Task DeleteAlbum_ExistingAlbum_RemovesItAndRecordsActivity()
        {
            var owner = TestEntities.User(1, "owner");
            var administrator = TestEntities.User(2, "administrator");
            var album = TestEntities.Album(owner.Id, "Doomed");
            await SeedAsync(owner, administrator, album);

            var result = await CreateAlbumHandler().Handle(
                new AdminDeleteAlbumCommand(administrator.Id, album.Id, "Duplicate"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Database.ChangeTracker.Clear();
            Assert.Empty(await Database.Albums.ToListAsync(TestContext.Current.CancellationToken));
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<DeletePicturesEvent>(item => item.OwnerUserId == owner.Id && item.LargeName == "large.webp"),
                Arg.Any<CancellationToken>());
            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(AdminChange.Deleted, activity.Change);
            Assert.Equal(AdminResourceKind.Album, activity.ResourceKind);
            Assert.Equal(album.Id, activity.ResourceId);
            Assert.Equal("Doomed", activity.ResourceName);
        }

        [Fact]
        public async Task DeleteAlbum_AlbumMissing_ReturnsNotFound()
        {
            var result = await CreateAlbumHandler().Handle(
                new AdminDeleteAlbumCommand(1, Guid.NewGuid(), "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }

        [Fact]
        public async Task DeleteAlbum_BlankReason_ReturnsValidationFailedAndKeepsTheAlbum()
        {
            var owner = TestEntities.User(1, "owner");
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, album);

            var result = await CreateAlbumHandler().Handle(
                new AdminDeleteAlbumCommand(owner.Id, album.Id, ""),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
            Assert.Single(await Database.Albums.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken));
        }
    }
}
