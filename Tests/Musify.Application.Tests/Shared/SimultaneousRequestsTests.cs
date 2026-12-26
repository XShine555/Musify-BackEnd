using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration;
using Musify.Application.Administration.Services;
using Musify.Application.Albums;
using Musify.Application.Contracts;
using Musify.Application.Likes;
using Musify.Application.Notifications;
using Musify.Application.Notifications.Services;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Services;
using Musify.Application.Users;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Shared
{
    /// <summary>The same request is sent twice at once, and the other one saves just before the one under test.</summary>
    public sealed class SimultaneousRequestsTests : HandlerTestBase
    {
        readonly User _owner = TestEntities.User(1, "owner");

        readonly User _guest = TestEntities.User(2, "guest");

        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        CancellationToken Token => TestContext.Current.CancellationToken;

        NotificationPublisher Publisher => new NotificationPublisher(Database, TestClock.Create());

        AdminActivityRecorder Recorder => new AdminActivityRecorder(Database, TestClock.Create());

        void BeforeSaving(Action change) => Database.SavingChanges += (_, _) => change();

        async Task<Track> SeedTrackWithCoAuthorAsync(CoAuthorStatus status)
        {
            var track = TestEntities.Track(_owner);
            await SeedAsync(_owner, _guest, track, TestEntities.TrackCoAuthor(track, _guest, _owner, status));

            return track;
        }

        async Task<PlayList> SeedPlayListWithCoAuthorAsync(CoAuthorStatus status)
        {
            var playList = TestEntities.PlayList(_owner.Id);
            await SeedAsync(_owner, _guest, playList, TestEntities.PlayListCoAuthor(playList, _guest, _owner, status));

            return playList;
        }

        void AcceptInvitations()
        {
            Database.TrackCoAuthors.ExecuteUpdate(updates => updates.SetProperty(item => item.Status, CoAuthorStatus.Accepted));
            Database.PlayListCoAuthors.ExecuteUpdate(updates => updates.SetProperty(item => item.Status, CoAuthorStatus.Accepted));
        }

        void DeleteCoAuthors()
        {
            Database.TrackCoAuthors.ExecuteDelete();
            Database.PlayListCoAuthors.ExecuteDelete();
        }

        [Fact]
        public async Task UnlikedTwice_StaysUnliked()
        {
            var track = TestEntities.Track(_owner);
            await SeedAsync(_owner, track, new TrackLike { UserId = _owner.Id, TrackId = track.Id, CreatedAt = TestClock.Now });
            BeforeSaving(() => Database.TrackLikes.ExecuteDelete());

            var result = await new ToggleTrackLikeCommandHandler(Database, NoOpLogger<ToggleTrackLikeCommandHandler>(), TestClock.Create())
                .Handle(new ToggleTrackLikeCommand(_owner.Id, track.Id), Token);

            Assert.False(result.AssertSuccess<bool>());
            Assert.False(await Database.TrackLikes.AnyAsync(Token));
        }

        [Fact]
        public async Task UnfollowedTwice_Succeeds()
        {
            await SeedAsync(
                _owner,
                _guest,
                new UserFollow { FollowerId = _guest.Id, FollowedId = _owner.Id, CreatedAt = TestClock.Now });
            BeforeSaving(() => Database.UserFollows.ExecuteDelete());

            var result = await new UnfollowUserCommandHandler(Database, NoOpLogger<UnfollowUserCommandHandler>())
                .Handle(new UnfollowUserCommand(_guest.Id, _owner.Id), Token);

            result.AssertSuccess();
        }

        [Fact]
        public async Task PlayListInvitationAcceptedTwice_ReturnsConflictWithoutASecondNotification()
        {
            var playList = await SeedPlayListWithCoAuthorAsync(CoAuthorStatus.Pending);
            BeforeSaving(AcceptInvitations);

            var result = await new AcceptPlayListCoAuthorInvitationCommandHandler(
                    Database, Publisher, TestClock.Create(), NoOpLogger<AcceptPlayListCoAuthorInvitationCommandHandler>())
                .Handle(new AcceptPlayListCoAuthorInvitationCommand(_guest.Id, playList.Id), Token);

            result.AssertError<Conflict>();
            Assert.False(await Database.Notifications.AnyAsync(Token));
        }

        [Fact]
        public async Task TrackInvitationAcceptedTwice_ReturnsConflictWithoutASecondNotification()
        {
            var track = await SeedTrackWithCoAuthorAsync(CoAuthorStatus.Pending);
            // The library already has the track, so its unique index does not reveal the other request.
            await SeedAsync(new UserHasTrack { UserId = _guest.Id, TrackId = track.Id });
            BeforeSaving(AcceptInvitations);

            var result = await new AcceptTrackCoAuthorInvitationCommandHandler(
                    Database, Publisher, TestClock.Create(), NoOpLogger<AcceptTrackCoAuthorInvitationCommandHandler>())
                .Handle(new AcceptTrackCoAuthorInvitationCommand(_guest.Id, track.Id), Token);

            result.AssertError<Conflict>();
            Assert.False(await Database.Notifications.AnyAsync(Token));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task PlayListInvitationRejectedTwiceOrAcceptedMeanwhile_IsNotAFailure(bool acceptsMeanwhile)
        {
            var playList = await SeedPlayListWithCoAuthorAsync(CoAuthorStatus.Pending);
            BeforeSaving(acceptsMeanwhile ? AcceptInvitations : DeleteCoAuthors);

            var result = await new RejectPlayListCoAuthorInvitationCommandHandler(
                    Database, Publisher, NoOpLogger<RejectPlayListCoAuthorInvitationCommandHandler>())
                .Handle(new RejectPlayListCoAuthorInvitationCommand(_guest.Id, playList.Id), Token);

            Assert.IsType(acceptsMeanwhile ? typeof(Conflict) : typeof(NotFound), result.Value);
            Assert.False(await Database.Notifications.AnyAsync(Token));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task TrackInvitationRejectedTwiceOrAcceptedMeanwhile_IsNotAFailure(bool acceptsMeanwhile)
        {
            var track = await SeedTrackWithCoAuthorAsync(CoAuthorStatus.Pending);
            BeforeSaving(acceptsMeanwhile ? AcceptInvitations : DeleteCoAuthors);

            var result = await new RejectTrackCoAuthorInvitationCommandHandler(
                    Database, Publisher, NoOpLogger<RejectTrackCoAuthorInvitationCommandHandler>())
                .Handle(new RejectTrackCoAuthorInvitationCommand(_guest.Id, track.Id), Token);

            Assert.IsType(acceptsMeanwhile ? typeof(Conflict) : typeof(NotFound), result.Value);
            Assert.False(await Database.Notifications.AnyAsync(Token));
        }

        [Fact]
        public async Task TrackRemovedTwiceFromAPlayListOrAlbum_ReturnsNotFound()
        {
            var track = TestEntities.Track(_owner);
            var playList = TestEntities.PlayList(_owner.Id);
            var album = TestEntities.Album(_owner.Id);
            await SeedAsync(
                _owner, track, playList, album,
                new PlayListHasTrack { PlayListId = playList.Id, TrackId = track.Id, AddedAt = TestClock.Now },
                new AlbumHasTrack { AlbumId = album.Id, TrackId = track.Id, AddedAt = TestClock.Now });
            BeforeSaving(() => Database.PlayListHasTracks.ExecuteDelete());

            var ofPlayList = await new RemoveTrackFromPlayListCommandHandler(
                    Database, new PlayListAccess(Database), NoOpLogger<RemoveTrackFromPlayListCommandHandler>())
                .Handle(new RemoveTrackFromPlayListCommand(_owner.Id, playList.Id, track.Id), Token);
            Database.ChangeTracker.Clear();
            BeforeSaving(() => Database.AlbumHasTracks.ExecuteDelete());
            var ofAlbum = await new RemoveTrackFromAlbumCommandHandler(Database, NoOpLogger<RemoveTrackFromAlbumCommandHandler>())
                .Handle(new RemoveTrackFromAlbumCommand(_owner.Id, album.Id, track.Id), Token);

            ofPlayList.AssertError<NotFound>();
            ofAlbum.AssertError<NotFound>();
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public async Task TrackCoAuthorRemovedTwiceOrAcceptingMeanwhile_IsNotAFailure(bool isAdministrator, bool acceptsMeanwhile)
        {
            var track = await SeedTrackWithCoAuthorAsync(CoAuthorStatus.Pending);
            BeforeSaving(acceptsMeanwhile ? AcceptInvitations : DeleteCoAuthors);

            IUnion result = isAdministrator
                ? await new AdminRemoveTrackCoAuthorCommandHandler(
                        Database, Recorder, Publisher, NoOpLogger<AdminRemoveTrackCoAuthorCommandHandler>())
                    .Handle(new AdminRemoveTrackCoAuthorCommand(_owner.Id, track.Id, _guest.Id, "Reason"), Token)
                : await new RemoveTrackCoAuthorCommandHandler(Database, Publisher, NoOpLogger<RemoveTrackCoAuthorCommandHandler>())
                    .Handle(new RemoveTrackCoAuthorCommand(_owner.Id, track.Id, _guest.Id), Token);

            Assert.IsType(acceptsMeanwhile ? typeof(Conflict) : typeof(NotFound), result.Value);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public async Task PlayListCoAuthorRemovedTwiceOrAcceptingMeanwhile_IsNotAFailure(bool isAdministrator, bool acceptsMeanwhile)
        {
            var playList = await SeedPlayListWithCoAuthorAsync(CoAuthorStatus.Pending);
            BeforeSaving(acceptsMeanwhile ? AcceptInvitations : DeleteCoAuthors);

            IUnion result = isAdministrator
                ? await new AdminRemovePlayListCoAuthorCommandHandler(
                        Database, Recorder, Publisher, NoOpLogger<AdminRemovePlayListCoAuthorCommandHandler>())
                    .Handle(new AdminRemovePlayListCoAuthorCommand(_owner.Id, playList.Id, _guest.Id, "Reason"), Token)
                : await new RemovePlayListCoAuthorCommandHandler(Database, Publisher, NoOpLogger<RemovePlayListCoAuthorCommandHandler>())
                    .Handle(new RemovePlayListCoAuthorCommand(_owner.Id, playList.Id, _guest.Id), Token);

            Assert.IsType(acceptsMeanwhile ? typeof(Conflict) : typeof(NotFound), result.Value);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ResourceDeletedMeanwhile_ReturnsNotFound(bool isAdministrator)
        {
            var track = TestEntities.Track(_owner);
            var playList = TestEntities.PlayList(_owner.Id);
            await SeedAsync(_owner, track, playList);

            BeforeSaving(() => Database.Tracks.ExecuteDelete());
            IUnion ofTrack = isAdministrator
                ? await new AdminDeleteTrackCommandHandler(Database, _eventBus, Recorder, NoOpLogger<AdminDeleteTrackCommandHandler>())
                    .Handle(new AdminDeleteTrackCommand(_owner.Id, track.Id, "Reason"), Token)
                : await new DeleteTrackCommandHandler(Database, _eventBus, NoOpLogger<DeleteTrackCommandHandler>())
                    .Handle(new DeleteTrackCommand(_owner.Id, track.Id), Token);
            Database.ChangeTracker.Clear();

            BeforeSaving(() => Database.PlayLists.ExecuteDelete());
            IUnion ofPlayList = isAdministrator
                ? await new AdminDeletePlayListCommandHandler(Database, _eventBus, Recorder, NoOpLogger<AdminDeletePlayListCommandHandler>())
                    .Handle(new AdminDeletePlayListCommand(_owner.Id, playList.Id, "Reason"), Token)
                : await new DeletePlayListCommandHandler(Database, _eventBus, NoOpLogger<DeletePlayListCommandHandler>())
                    .Handle(new DeletePlayListCommand(_owner.Id, playList.Id), Token);

            Assert.IsType<NotFound>(ofTrack.Value);
            Assert.IsType<NotFound>(ofPlayList.Value);
        }

        [Fact]
        public async Task NotificationRemovedMeanwhile_ReturnsNotFound()
        {
            var notification = TestEntities.Notification(_owner, _guest);
            await SeedAsync(_owner, _guest, notification);
            BeforeSaving(() => Database.Notifications.ExecuteDelete());

            var result = await new MarkNotificationReadCommandHandler(
                    Database, TestClock.Create(), NoOpLogger<MarkNotificationReadCommandHandler>())
                .Handle(new MarkNotificationReadCommand(_owner.Id, notification.Id), Token);

            result.AssertError<NotFound>();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task TrackEditedTwice_ReturnsConflict(bool isAdministrator)
        {
            var track = TestEntities.Track(_owner, tags: [Genre.Pop]);
            await SeedAsync(_owner, track);
            BeforeSaving(() => Database.TrackTags.ExecuteDelete());

            IUnion result = isAdministrator
                ? await new AdminChangeTrackCommandHandler(Database, Recorder, NoOpLogger<AdminChangeTrackCommandHandler>())
                    .Handle(new AdminChangeTrackCommand(_owner.Id, track.Id, _owner.Id, "Title", [Genre.Rock], IsExplicit: null, "Reason"), Token)
                : await new ChangeTrackCommandHandler(Database, new TrackAccess(Database), NoOpLogger<ChangeTrackCommandHandler>())
                    .Handle(new ChangeTrackCommand(_owner.Id, track.Id, "Title", [Genre.Rock]), Token);

            Assert.IsType<Conflict>(result.Value);
        }

        [Fact]
        public async Task TrackListEditedTwice_ReturnsConflict()
        {
            var track = TestEntities.Track(_owner);
            var playList = TestEntities.PlayList(_owner.Id);
            var album = TestEntities.Album(_owner.Id);
            await SeedAsync(
                _owner, track, playList, album,
                new PlayListHasTrack { PlayListId = playList.Id, TrackId = track.Id, AddedAt = TestClock.Now },
                new AlbumHasTrack { AlbumId = album.Id, TrackId = track.Id, AddedAt = TestClock.Now });

            BeforeSaving(() => Database.PlayListHasTracks.ExecuteDelete());
            var ofPlayList = await new AdminChangePlayListCommandHandler(
                    Database, Recorder, TestClock.Create(), NoOpLogger<AdminChangePlayListCommandHandler>())
                .Handle(new AdminChangePlayListCommand(_owner.Id, playList.Id, _owner.Id, "Name", null, PlaylistVisibility.Private, [], "Reason"), Token);
            Database.ChangeTracker.Clear();
            BeforeSaving(() => Database.AlbumHasTracks.ExecuteDelete());
            var ofAlbum = await new AdminChangeAlbumCommandHandler(
                    Database, Recorder, TestClock.Create(), NoOpLogger<AdminChangeAlbumCommandHandler>())
                .Handle(new AdminChangeAlbumCommand(_owner.Id, album.Id, _owner.Id, "Title", null, null, [], "Reason"), Token);

            ofPlayList.AssertError<Conflict>();
            ofAlbum.AssertError<Conflict>();
        }
    }
}
