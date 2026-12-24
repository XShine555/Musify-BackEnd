using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration;
using Musify.Application.Administration.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Administration
{
    public sealed class AdminFeaturePlayListCommandHandlerTests : HandlerTestBase
    {
        AdminFeaturePlayListCommandHandler CreateHandler() => new AdminFeaturePlayListCommandHandler(
            Database,
            new AdminActivityRecorder(Database, TestClock.Create()),
            TestClock.Create(),
            NoOpLogger<AdminFeaturePlayListCommandHandler>());

        [Fact]
        public async Task Handle_Featured_TakesThePlaceOfTheCurrentOneAndRecordsTheChange()
        {
            var owner = TestEntities.User();
            var current = TestEntities.PlayList(owner.Id, "Current", visibility: PlaylistVisibility.Public);
            current.FeaturedAt = TestClock.Now.AddDays(-1);
            var next = TestEntities.PlayList(owner.Id, "Next", visibility: PlaylistVisibility.Public);
            await SeedAsync(owner, current, next);

            var result = await CreateHandler().Handle(
                new AdminFeaturePlayListCommand(owner.Id, next.Id, IsFeatured: true, "New month"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Database.ChangeTracker.Clear();
            var featured = await Database.PlayLists
                .SingleAsync(playList => playList.FeaturedAt.HasValue, TestContext.Current.CancellationToken);
            Assert.Equal(next.Id, featured.Id);
            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(next.Id, activity.ResourceId);
            Assert.Equal("New month", activity.Reason);
        }

        [Fact]
        public async Task Handle_NotFeaturedAnymore_LeavesHomeWithoutAFeaturedPlayList()
        {
            var owner = TestEntities.User();
            var current = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Private);
            current.FeaturedAt = TestClock.Now;
            await SeedAsync(owner, current);

            var result = await CreateHandler().Handle(
                new AdminFeaturePlayListCommand(owner.Id, current.Id, IsFeatured: false, "Out of season"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Database.ChangeTracker.Clear();
            Assert.False(await Database.PlayLists
                .AnyAsync(playList => playList.FeaturedAt.HasValue, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_PrivatePlayList_ReturnsValidationFailedAndKeepsTheCurrentOne()
        {
            var owner = TestEntities.User();
            var current = TestEntities.PlayList(owner.Id, "Current", visibility: PlaylistVisibility.Public);
            current.FeaturedAt = TestClock.Now;
            var hidden = TestEntities.PlayList(owner.Id, "Hidden", visibility: PlaylistVisibility.Private);
            await SeedAsync(owner, current, hidden);

            var result = await CreateHandler().Handle(
                new AdminFeaturePlayListCommand(owner.Id, hidden.Id, IsFeatured: true, "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
            Database.ChangeTracker.Clear();
            var featured = await Database.PlayLists
                .SingleAsync(playList => playList.FeaturedAt.HasValue, TestContext.Current.CancellationToken);
            Assert.Equal(current.Id, featured.Id);
        }

        [Fact]
        public async Task Handle_UnknownPlayList_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(
                new AdminFeaturePlayListCommand(1, Guid.NewGuid(), IsFeatured: true, "Reason"),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }
    }
}
