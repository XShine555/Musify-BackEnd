using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Services;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class PlayListCoAuthorAccessTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        PlayListAccess Access => new PlayListAccess(Database);

        ChangePlayListCommandHandler CreateChangeHandler() => new ChangePlayListCommandHandler(
            Database,
            Access,
            NoOpLogger<ChangePlayListCommandHandler>());

        [Fact]
        public async Task ChangePlayList_AcceptedCoAuthor_EditsNameAndDescriptionKeepingVisibility()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id, "Old", visibility: PlaylistVisibility.Public);
            await SeedAsync(owner, coAuthor, playList, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await CreateChangeHandler().Handle(
                new ChangePlayListCommand(coAuthor.Id, playList.Id, "New", "Description", PlaylistVisibility.Public),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<PlayListApplicationResponse>();
            Assert.Equal("New", response.Name);
            Assert.Equal(PlaylistVisibility.Public, response.Visibility);
            Assert.Equal(ResourceRole.CoAuthor, response.Role);
            Assert.Equal(coAuthor.Id, Assert.Single(response.CoAuthors).UserId);
        }

        [Fact]
        public async Task ChangePlayList_CoAuthorChangesVisibility_ReturnsForbiddenAndChangesNothing()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id, "Old", visibility: PlaylistVisibility.Private);
            await SeedAsync(owner, coAuthor, playList, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await CreateChangeHandler().Handle(
                new ChangePlayListCommand(coAuthor.Id, playList.Id, "New", null, PlaylistVisibility.Public),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.Equal("Old", playList.Name);
            Assert.Equal(PlaylistVisibility.Private, playList.Visibility);
        }

        [Fact]
        public async Task ChangePlayList_OwnerChangesVisibility_Succeeds()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Private);
            await SeedAsync(owner, coAuthor, playList, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await CreateChangeHandler().Handle(
                new ChangePlayListCommand(owner.Id, playList.Id, "Name", null, PlaylistVisibility.Public),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<PlayListApplicationResponse>();
            Assert.Equal(PlaylistVisibility.Public, response.Visibility);
            Assert.Equal(ResourceRole.Owner, response.Role);
        }

        [Fact]
        public async Task ChangePlayList_PendingInvitee_ReturnsForbidden()
        {
            var owner = TestEntities.User(1, "owner");
            var pending = TestEntities.User(2, "pending");
            var playList = TestEntities.PlayList(owner.Id, "Original");
            await SeedAsync(
                owner,
                pending,
                playList,
                TestEntities.PlayListCoAuthor(playList, pending, owner, CoAuthorStatus.Pending));

            var result = await CreateChangeHandler().Handle(
                new ChangePlayListCommand(pending.Id, playList.Id, "Hijacked", null, PlaylistVisibility.Private),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.Equal("Original", playList.Name);
        }

        [Fact]
        public async Task ChangePlayListImage_AcceptedCoAuthor_PublishesTheEventWithThePathOfTheOwner()
        {
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id);
            var intent = TestEntities.UploadIntent(
                coAuthor.Id,
                UploadIntentPurpose.PlayListPicture,
                objectName: "co-author-cover.webp");
            await SeedAsync(owner, coAuthor, playList, intent, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));
            var handler = new ChangePlayListImageCommandHandler(
                _eventBus,
                Database,
                Access,
                new UploadIntentValidator(Database, _storageService, TestClock.Create()),
                NoOpLogger<ChangePlayListImageCommandHandler>(),
                TestConfigurations.Storage(),
                TestConfigurations.PlayList(),
                TestConfigurations.UploadIntent());

            var result = await handler.Handle(
                new ChangePlayListImageCommand(coAuthor.Id, playList.Id, intent.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var ownerPath = TestConfigurations.PlayList().Routes.BuildOriginalPicturePath(owner.Id, "co-author-cover.webp");
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<ChangePlayListPictureSourceEvent>(message => message.PictureDestinationKey == ownerPath),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task DeletePlayList_AcceptedCoAuthor_ReturnsForbidden()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, coAuthor, playList, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await new DeletePlayListCommandHandler(
                Database,
                _eventBus,
                NoOpLogger<DeletePlayListCommandHandler>()).Handle(
                    new DeletePlayListCommand(coAuthor.Id, playList.Id),
                    TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.Equal(LifeCycleStatus.Active, playList.LifeCycleStatus);
            await _eventBus.DidNotReceive().PublishAsync(
                Arg.Any<DeletePlayListEvent>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task AddAndRemoveTrack_AcceptedCoAuthor_ChangesThePlayList()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, coAuthor, playList, track, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var added = await new AddTrackToPlayListCommandHandler(
                Database,
                Access,
                NoOpLogger<AddTrackToPlayListCommandHandler>(),
                TestClock.Create()).Handle(
                    new AddTrackToPlayListCommand(coAuthor.Id, playList.Id, track.Id),
                    TestContext.Current.CancellationToken);
            Assert.True(await Database.PlayListHasTracks.AnyAsync(TestContext.Current.CancellationToken));

            var removed = await new RemoveTrackFromPlayListCommandHandler(
                Database,
                Access,
                NoOpLogger<RemoveTrackFromPlayListCommandHandler>()).Handle(
                    new RemoveTrackFromPlayListCommand(coAuthor.Id, playList.Id, track.Id),
                    TestContext.Current.CancellationToken);

            added.AssertSuccess();
            removed.AssertSuccess();
            Assert.False(await Database.PlayListHasTracks.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task AddTrack_PendingInvitee_ReturnsForbidden()
        {
            var owner = TestEntities.User(1, "owner");
            var pending = TestEntities.User(2, "pending");
            var playList = TestEntities.PlayList(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                pending,
                playList,
                track,
                TestEntities.PlayListCoAuthor(playList, pending, owner, CoAuthorStatus.Pending));

            var result = await new AddTrackToPlayListCommandHandler(
                Database,
                Access,
                NoOpLogger<AddTrackToPlayListCommandHandler>(),
                TestClock.Create()).Handle(
                    new AddTrackToPlayListCommand(pending.Id, playList.Id, track.Id),
                    TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
        }

        [Fact]
        public async Task PrivatePlayList_AcceptedCoAuthorCanViewItsDetailsCoverAndTracks()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Private);
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                coAuthor,
                playList,
                track,
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = track.Id },
                TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var details = await new GetPlayListByIdQueryHandler(Database, Access).Handle(
                new GetPlayListByIdQuery(playList.Id, coAuthor.Id),
                TestContext.Current.CancellationToken);
            var cover = await new GetPlayListCoverQueryHandler(
                Database,
                Access,
                TestConfigurations.Storage(),
                TestConfigurations.PlayList()).Handle(
                    new GetPlayListCoverQuery(playList.Id, PictureSize.Small, coAuthor.Id),
                    TestContext.Current.CancellationToken);
            var tracks = await new GetPlayListTracksQueryHandler(Database, Access).Handle(
                new GetPlayListTracksQuery(playList.Id, 1, 10, coAuthor.Id),
                TestContext.Current.CancellationToken);

            Assert.Equal(ResourceRole.CoAuthor, details.AssertSuccess<PlayListApplicationResponse>().Role);
            cover.AssertSuccess();
            Assert.Equal(track.Id, Assert.Single(tracks.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items).Id);
        }

        [Fact]
        public async Task PrivatePlayList_PendingInviteeAndStrangerCannotViewIt()
        {
            var owner = TestEntities.User(1, "owner");
            var pending = TestEntities.User(2, "pending");
            var stranger = TestEntities.User(3, "stranger");
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Private);
            await SeedAsync(
                owner,
                pending,
                stranger,
                playList,
                TestEntities.PlayListCoAuthor(playList, pending, owner, CoAuthorStatus.Pending));
            var handler = new GetPlayListByIdQueryHandler(Database, Access);

            var asPending = await handler.Handle(
                new GetPlayListByIdQuery(playList.Id, pending.Id),
                TestContext.Current.CancellationToken);
            var asStranger = await handler.Handle(
                new GetPlayListByIdQuery(playList.Id, stranger.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(asPending.Value);
            Assert.IsAssignableFrom<NotFound>(asStranger.Value);
        }

        [Fact]
        public async Task GetPlayListById_PublicPlayList_ExposesOnlyAcceptedCoAuthorsWithTheRoleOfTheRequester()
        {
            var owner = TestEntities.User(1, "owner");
            var accepted = TestEntities.User(2, "accepted");
            var pending = TestEntities.User(3, "pending");
            var stranger = TestEntities.User(4, "stranger");
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Public);
            await SeedAsync(
                owner,
                accepted,
                pending,
                stranger,
                playList,
                TestEntities.PlayListCoAuthor(playList, accepted, owner),
                TestEntities.PlayListCoAuthor(playList, pending, owner, CoAuthorStatus.Pending));

            var result = await new GetPlayListByIdQueryHandler(Database, Access).Handle(
                new GetPlayListByIdQuery(playList.Id, stranger.Id),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<PlayListApplicationResponse>();
            Assert.Equal(ResourceRole.None, response.Role);
            var coAuthor = Assert.Single(response.CoAuthors);
            Assert.Equal(accepted.Id, coAuthor.UserId);
            Assert.Equal("accepted", coAuthor.Name);
        }

        [Fact]
        public async Task GetPlayListsByUserId_ListsAcceptedCoAuthoredPlayListsAndHidesPrivateOnesFromOthers()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var privateShared = TestEntities.PlayList(owner.Id, "Private shared", visibility: PlaylistVisibility.Private);
            var publicShared = TestEntities.PlayList(owner.Id, "Public shared", visibility: PlaylistVisibility.Public);
            var invited = TestEntities.PlayList(owner.Id, "Invited", visibility: PlaylistVisibility.Public);
            await SeedAsync(
                owner,
                coAuthor,
                privateShared,
                publicShared,
                invited,
                TestEntities.PlayListCoAuthor(privateShared, coAuthor, owner),
                TestEntities.PlayListCoAuthor(publicShared, coAuthor, owner),
                TestEntities.PlayListCoAuthor(invited, coAuthor, owner, CoAuthorStatus.Pending));
            var handler = new GetPlayListsByUserIdQueryHandler(Database);

            var asSelf = await handler.Handle(
                new GetPlayListsByUserIdQuery(coAuthor.Id, null, 1, 10, OnlyPublic: false, RequestingUserId: coAuthor.Id),
                TestContext.Current.CancellationToken);
            var asOther = await handler.Handle(
                new GetPlayListsByUserIdQuery(coAuthor.Id, null, 1, 10, OnlyPublic: true, RequestingUserId: owner.Id),
                TestContext.Current.CancellationToken);

            var selfPage = asSelf.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>();
            Assert.Equal(["Private shared", "Public shared"], selfPage.Items.Select(item => item.Name).Order());
            Assert.All(selfPage.Items, item => Assert.Equal(ResourceRole.CoAuthor, item.Role));
            var otherPage = asOther.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>();
            var visible = Assert.Single(otherPage.Items);
            Assert.Equal("Public shared", visible.Name);
            Assert.Equal(ResourceRole.Owner, visible.Role);
        }

        [Fact]
        public async Task PlayBackContext_PrivatePlayList_ResolvesForAcceptedCoAuthorButNotForPendingOrStranger()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var pending = TestEntities.User(3, "pending");
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Private);
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                coAuthor,
                pending,
                playList,
                track,
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = track.Id },
                TestEntities.PlayListCoAuthor(playList, coAuthor, owner),
                TestEntities.PlayListCoAuthor(playList, pending, owner, CoAuthorStatus.Pending));
            var resolver = new PlayBackContextResolver(Database, Access, TestConfigurations.PlayBack());
            var context = new PlaylistPlayBackContext(playList.Id);

            var asCoAuthor = await resolver.ResolveAsync(coAuthor.Id, context, TestContext.Current.CancellationToken);
            var asPending = await resolver.ResolveAsync(pending.Id, context, TestContext.Current.CancellationToken);

            Assert.Single(asCoAuthor.AssertSuccess<List<Musify.Application.PlayBack.Models.QueueEntry>>());
            Assert.IsAssignableFrom<NotFound>(asPending.Value);
        }
    }
}
