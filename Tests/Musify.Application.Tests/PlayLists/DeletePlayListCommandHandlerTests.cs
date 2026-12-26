using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class DeletePlayListCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        DeletePlayListCommandHandler CreateHandler() => new DeletePlayListCommandHandler(Database, _eventBus, NoOpLogger<DeletePlayListCommandHandler>());

        [Fact]
        public async Task Handle_Owner_MarksPlayListAsRemoving()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new DeletePlayListCommand(owner.Id, playList.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.PlayLists.SingleAsync(item => item.Id == playList.Id, TestContext.Current.CancellationToken);
            Assert.Equal(LifeCycleStatus.Removing, stored.LifeCycleStatus);
            await _eventBus.Received(1).PublishAsync(Arg.Any<Musify.Application.Events.DeletePlayListEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_PlayListMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new DeletePlayListCommand(1, Guid.NewGuid()), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndKeepsThePlayList()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, stranger, playList);

            var result = await CreateHandler().Handle(new DeletePlayListCommand(stranger.Id, playList.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            var stored = await StoredData.PlayLists.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(playList.LifeCycleStatus, stored.LifeCycleStatus);
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<Musify.Application.Events.DeletePlayListEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_AlreadyRemoving_ReturnsConflictWithoutPublishingAgain()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new DeletePlayListCommand(owner.Id, playList.Id), TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<Musify.Application.Events.DeletePlayListEvent>(), Arg.Any<CancellationToken>());
        }
    }
}
