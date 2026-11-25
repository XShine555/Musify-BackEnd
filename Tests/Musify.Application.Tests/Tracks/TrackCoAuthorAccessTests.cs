using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class TrackCoAuthorAccessTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        ChangeTrackCommandHandler CreateChangeHandler() => new ChangeTrackCommandHandler(
            Database,
            new TrackAccess(Database),
            NoOpLogger<ChangeTrackCommandHandler>());

        ChangeTrackImageCommandHandler CreateChangeImageHandler() => new ChangeTrackImageCommandHandler(
            Database,
            new TrackAccess(Database),
            _eventBus,
            new UploadIntentValidator(Database, _storageService, TestClock.Create()),
            NoOpLogger<ChangeTrackImageCommandHandler>(),
            TestConfigurations.Storage(),
            TestConfigurations.Track(),
            TestConfigurations.UploadIntent());

        DeleteTrackCommandHandler CreateDeleteHandler() => new DeleteTrackCommandHandler(
            Database,
            _eventBus,
            NoOpLogger<DeleteTrackCommandHandler>());

        [Fact]
        public async Task ChangeTrack_AcceptedCoAuthor_EditsTheTrackAndSeesTheCoAuthorRole()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var track = TestEntities.Track(owner, "Old");
            await SeedAsync(owner, coAuthor, track, TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateChangeHandler().Handle(
                new ChangeTrackCommand(coAuthor.Id, track.Id, "New", [Genre.Rock]),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<TrackApplicationResponse>();
            Assert.Equal("New", response.Title);
            Assert.Equal(owner.Id, response.OwnerUserId);
            Assert.Equal(ResourceRole.CoAuthor, response.Role);
            var listed = Assert.Single(response.CoAuthors);
            Assert.Equal(coAuthor.Id, listed.UserId);
            Assert.Equal("co-author", listed.Name);
        }

        [Fact]
        public async Task ChangeTrack_Owner_SeesTheOwnerRoleAndOnlyAcceptedCoAuthors()
        {
            var owner = TestEntities.User(1, "owner");
            var accepted = TestEntities.User(2, "accepted");
            var pending = TestEntities.User(3, "pending");
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                accepted,
                pending,
                track,
                TestEntities.TrackCoAuthor(track, accepted, owner),
                TestEntities.TrackCoAuthor(track, pending, owner, CoAuthorStatus.Pending));

            var result = await CreateChangeHandler().Handle(
                new ChangeTrackCommand(owner.Id, track.Id, "Title", [Genre.Pop]),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<TrackApplicationResponse>();
            Assert.Equal(ResourceRole.Owner, response.Role);
            Assert.Equal(accepted.Id, Assert.Single(response.CoAuthors).UserId);
        }

        [Fact]
        public async Task ChangeTrack_PendingInvitee_ReturnsForbiddenAndLeavesTheTrackUnchanged()
        {
            var owner = TestEntities.User(1, "owner");
            var pending = TestEntities.User(2, "pending");
            var track = TestEntities.Track(owner, "Original");
            await SeedAsync(
                owner,
                pending,
                track,
                TestEntities.TrackCoAuthor(track, pending, owner, CoAuthorStatus.Pending));

            var result = await CreateChangeHandler().Handle(
                new ChangeTrackCommand(pending.Id, track.Id, "Hijacked", [Genre.Rock]),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.Equal("Original", track.Title);
        }

        [Fact]
        public async Task ChangeTrackImage_AcceptedCoAuthor_PublishesTheEventWithThePathOfTheOwner()
        {
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var track = TestEntities.Track(owner);
            var intent = TestEntities.UploadIntent(coAuthor.Id, objectName: "co-author-cover.webp");
            await SeedAsync(owner, coAuthor, track, intent, TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateChangeImageHandler().Handle(
                new ChangeTrackImageCommand(coAuthor.Id, track.Id, intent.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var ownerPath = TestConfigurations.Track().Routes.BuildOriginalPicturePath(owner.Id, "co-author-cover.webp");
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<ChangeTrackPictureSourceEvent>(message => message.PictureDestinationKey == ownerPath),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ChangeTrackImage_Stranger_ReturnsForbidden()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var track = TestEntities.Track(owner);
            var intent = TestEntities.UploadIntent(stranger.Id);
            await SeedAsync(owner, stranger, track, intent);

            var result = await CreateChangeImageHandler().Handle(
                new ChangeTrackImageCommand(stranger.Id, track.Id, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
        }

        [Fact]
        public async Task DeleteTrack_AcceptedCoAuthor_ReturnsForbiddenWithoutPublishing()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, coAuthor, track, TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateDeleteHandler().Handle(
                new DeleteTrackCommand(coAuthor.Id, track.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.Equal(LifeCycleStatus.Active, track.LifeCycleStatus);
            await _eventBus.DidNotReceive().PublishAsync(
                Arg.Any<DeleteTrackEvent>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task GetTracksByUserId_IncludesAcceptedCoAuthoredTracksOnly()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var own = TestEntities.Track(coAuthor, "Own");
            var shared = TestEntities.Track(owner, "Shared");
            var invited = TestEntities.Track(owner, "Invited");
            await SeedAsync(
                owner,
                coAuthor,
                own,
                shared,
                invited,
                TestEntities.TrackCoAuthor(shared, coAuthor, owner),
                TestEntities.TrackCoAuthor(invited, coAuthor, owner, CoAuthorStatus.Pending));

            var result = await new GetTracksByUserIdQueryHandler(Database).Handle(
                new GetTracksByUserIdQuery(coAuthor.Id, null, 1, 10, coAuthor.Id, null, null, null),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>();
            Assert.Equal(["Own", "Shared"], page.Items.Select(item => item.Title).Order());
            var sharedItem = page.Items.Single(item => item.Title == "Shared");
            Assert.Equal(ResourceRole.CoAuthor, sharedItem.Role);
            Assert.Equal("owner", sharedItem.Artist);
            Assert.Equal(ResourceRole.Owner, page.Items.Single(item => item.Title == "Own").Role);
        }

        [Fact]
        public async Task GetTrackById_ExposesAcceptedCoAuthorsAndTheRoleOfTheRequester()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var stranger = TestEntities.User(3, "stranger");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, coAuthor, stranger, track, TestEntities.TrackCoAuthor(track, coAuthor, owner));
            var handler = new GetTrackByIdQueryHandler(Database);

            var asOwner = await handler.Handle(
                new GetTrackByIdQuery(track.Id, owner.Id),
                TestContext.Current.CancellationToken);
            var asCoAuthor = await handler.Handle(
                new GetTrackByIdQuery(track.Id, coAuthor.Id),
                TestContext.Current.CancellationToken);
            var asStranger = await handler.Handle(
                new GetTrackByIdQuery(track.Id, stranger.Id),
                TestContext.Current.CancellationToken);
            var anonymous = await handler.Handle(
                new GetTrackByIdQuery(track.Id, RequestingUserId: null),
                TestContext.Current.CancellationToken);

            Assert.Equal(ResourceRole.Owner, asOwner.AssertSuccess<TrackApplicationResponse>().Role);
            Assert.Equal(ResourceRole.CoAuthor, asCoAuthor.AssertSuccess<TrackApplicationResponse>().Role);
            Assert.Equal(ResourceRole.None, asStranger.AssertSuccess<TrackApplicationResponse>().Role);
            Assert.Equal(ResourceRole.None, anonymous.AssertSuccess<TrackApplicationResponse>().Role);
            Assert.Equal(coAuthor.Id, Assert.Single(asStranger.AssertSuccess<TrackApplicationResponse>().CoAuthors).UserId);
        }
    }
}
