using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration;
using Musify.Application.Administration.Services;
using Musify.Application.Albums;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Notifications;
using Musify.Application.Notifications.Services;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Services;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Notifications;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Musify.Application.Tests.Shared
{
    /// <summary>What handlers do when they cannot save or publish. One operation of each kind stands for the rest.</summary>
    public sealed class SaveFailureTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly TimeProvider _clock = TestClock.Create();

        readonly User _owner = TestEntities.User(1, "owner");

        readonly User _invitee = TestEntities.User(2, "invitee");

        readonly Track _track;

        readonly PlayList _playList;

        readonly Album _album;

        readonly Notification _notification;

        public SaveFailureTests()
        {
            _track = TestEntities.Track(_owner);
            _playList = TestEntities.PlayList(_owner.Id);
            _album = TestEntities.Album(_owner.Id);
            _notification = TestEntities.Notification(_owner, _invitee);
        }

        public static TheoryData<string> Operations =>
        [
            nameof(ChangeTrackCommand),
            nameof(DeleteTrackCommand),
            nameof(InviteTrackCoAuthorCommand),
            nameof(CreatePlayListCommand),
            nameof(ChangePlayListCommand),
            nameof(DeletePlayListCommand),
            nameof(ChangeAlbumCommand),
            nameof(MarkNotificationReadCommand),
            nameof(AdminDeleteTrackCommand)
        ];

        Task SeedAsync() => SeedAsync(_owner, _invitee, _track, _playList, _album, _notification);

        async Task<IUnion> RunAsync(string operation, CancellationToken cancellationToken) => operation switch
        {
            nameof(ChangeTrackCommand) => await new ChangeTrackCommandHandler(
                    Database, new TrackAccess(Database), NoOpLogger<ChangeTrackCommandHandler>())
                .Handle(new ChangeTrackCommand(_owner.Id, _track.Id, "Changed", [Genre.Jazz]), cancellationToken),
            nameof(DeleteTrackCommand) => await new DeleteTrackCommandHandler(
                    Database, _eventBus, NoOpLogger<DeleteTrackCommandHandler>())
                .Handle(new DeleteTrackCommand(_owner.Id, _track.Id), cancellationToken),
            nameof(InviteTrackCoAuthorCommand) => await new InviteTrackCoAuthorCommandHandler(
                    Database,
                    new NotificationPublisher(Database, _clock),
                    TestConfigurations.CoAuthor(),
                    _clock,
                    NoOpLogger<InviteTrackCoAuthorCommandHandler>())
                .Handle(new InviteTrackCoAuthorCommand(_owner.Id, _track.Id, _invitee.Id), cancellationToken),
            nameof(CreatePlayListCommand) => await new CreatePlayListCommandHandler(
                    _eventBus,
                    Database,
                    new UploadIntentValidator(Database, Substitute.For<IStorageService>(), _clock),
                    NoOpLogger<CreatePlayListCommandHandler>(),
                    TestConfigurations.Storage(),
                    TestConfigurations.PlayList(),
                    TestConfigurations.UploadIntent())
                .Handle(new CreatePlayListCommand(_owner.Id, "New", null, null), cancellationToken),
            nameof(ChangePlayListCommand) => await new ChangePlayListCommandHandler(
                    Database, new PlayListAccess(Database), NoOpLogger<ChangePlayListCommandHandler>())
                .Handle(
                    new ChangePlayListCommand(_owner.Id, _playList.Id, "Changed", null, PlaylistVisibility.Public),
                    cancellationToken),
            nameof(DeletePlayListCommand) => await new DeletePlayListCommandHandler(
                    Database, _eventBus, NoOpLogger<DeletePlayListCommandHandler>())
                .Handle(new DeletePlayListCommand(_owner.Id, _playList.Id), cancellationToken),
            nameof(ChangeAlbumCommand) => await new ChangeAlbumCommandHandler(
                    Database, NoOpLogger<ChangeAlbumCommandHandler>())
                .Handle(new ChangeAlbumCommand(_owner.Id, _album.Id, "Changed", null, null), cancellationToken),
            nameof(MarkNotificationReadCommand) => await new MarkNotificationReadCommandHandler(
                    Database, _clock, NoOpLogger<MarkNotificationReadCommandHandler>())
                .Handle(new MarkNotificationReadCommand(_owner.Id, _notification.Id), cancellationToken),
            nameof(AdminDeleteTrackCommand) => await new AdminDeleteTrackCommandHandler(
                    Database,
                    _eventBus,
                    new AdminActivityRecorder(Database, _clock),
                    NoOpLogger<AdminDeleteTrackCommandHandler>())
                .Handle(new AdminDeleteTrackCommand(_owner.Id, _track.Id, "Reason"), cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unknown operation.")
        };

        [Theory]
        [MemberData(nameof(Operations))]
        public async Task SaveFails_ReturnsFailure(string operation)
        {
            await SeedAsync();
            OnNextSave(() => throw new InvalidOperationException("The database is down."));

            var result = await RunAsync(operation, TestContext.Current.CancellationToken);

            result.AssertError<Failure>();
        }

        [Theory]
        [MemberData(nameof(Operations))]
        public async Task RequestCancelledWhileSaving_IsNotReportedAsAFailure(string operation)
        {
            await SeedAsync();
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            OnNextSave(() =>
            {
                cancellation.Cancel();
                cancellation.Token.ThrowIfCancellationRequested();
            });

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(operation, cancellation.Token));
        }

        [Fact]
        public async Task PublicationFails_ReturnsFailureAndKeepsTheResource()
        {
            await SeedAsync();
            var brokerFailure = new InvalidOperationException("The broker is down.");
            _eventBus.PublishAsync(Arg.Any<DeleteTrackEvent>(), Arg.Any<CancellationToken>()).ThrowsAsync(brokerFailure);
            _eventBus.PublishAsync(Arg.Any<DeletePlayListEvent>(), Arg.Any<CancellationToken>()).ThrowsAsync(brokerFailure);

            var trackDeletion = await RunAsync(nameof(DeleteTrackCommand), TestContext.Current.CancellationToken);
            var playListDeletion = await RunAsync(nameof(DeletePlayListCommand), TestContext.Current.CancellationToken);

            trackDeletion.AssertError<Failure>();
            playListDeletion.AssertError<Failure>();
            var track = await StoredData.Tracks.SingleAsync(TestContext.Current.CancellationToken);
            var playList = await StoredData.PlayLists.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(LifeCycleStatus.Active, track.LifeCycleStatus);
            Assert.Equal(LifeCycleStatus.Active, playList.LifeCycleStatus);
        }
    }
}
