using Microsoft.EntityFrameworkCore;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class ChangeTrackCommandHandlerTests : HandlerTestBase
    {
        ChangeTrackCommandHandler CreateHandler() => new ChangeTrackCommandHandler(
            Database,
            new TrackAccess(Database),
            NoOpLogger<ChangeTrackCommandHandler>());

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Handle_EmptyTitle_RejectsWithoutChangingTrack(string title)
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, "Original", tags: [Genre.Pop]);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new ChangeTrackCommand(owner.Id, track.Id, title, [Genre.Rock]),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
            var stored = await StoredData.Tracks.SingleAsync(item => item.Id == track.Id, TestContext.Current.CancellationToken);
            Assert.Equal("Original", stored.Title);
        }

        [Fact]
        public async Task Handle_OwnerChangesTitleAndGenres_LeavesOtherTrackDataUnchanged()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, "Old Title", isExplicit: true, tags: [Genre.Pop]);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new ChangeTrackCommand(owner.Id, track.Id, "  New Title  ", [Genre.Rock, Genre.Indie]),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("New Title", result.AssertSuccess<TrackApplicationResponse>().Title);
            Assert.Equal([Genre.Rock, Genre.Indie], result.AssertSuccess<TrackApplicationResponse>().Tags);
            Assert.True(result.AssertSuccess<TrackApplicationResponse>().IsExplicit);

            var stored = await StoredData.Tracks
                .Include(item => item.Tags)
                .SingleAsync(item => item.Id == track.Id, TestContext.Current.CancellationToken);
            Assert.Equal("NEW TITLE", stored.NormalizedTitle);
            Assert.Equal("original.webp", stored.Pictures.OriginalName);
            Assert.Equal("original.mp3", stored.Audio.OriginalName);
            Assert.Equal([Genre.Rock, Genre.Indie], stored.Tags.Select(tag => tag.Tag).Order());
        }

        [Fact]
        public async Task Handle_ReplacementTags_ReplaceTheStoredTagsCompletely()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, tags: [Genre.Pop, Genre.Rock]);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new ChangeTrackCommand(owner.Id, track.Id, "Title", [Genre.Jazz]),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal([Genre.Jazz], result.AssertSuccess<TrackApplicationResponse>().Tags);
            var storedTag = await StoredData.TrackTags.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(Genre.Jazz, storedTag.Tag);
        }

        [Fact]
        public async Task Handle_EmptyTags_ReturnsValidationError()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, tags: [Genre.Pop]);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new ChangeTrackCommand(owner.Id, track.Id, "Title", []),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task Handle_IncompatibleGenres_ReturnsValidationError()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new ChangeTrackCommand(owner.Id, track.Id, "Updated", [Genre.Classical, Genre.Metal]),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(
                new ChangeTrackCommand(1, Guid.NewGuid(), "Updated", [Genre.Jazz]),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndKeepsTheTrack()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var track = TestEntities.Track(owner, "Original", tags: [Genre.Pop]);
            await SeedAsync(owner, stranger, track);

            var result = await CreateHandler().Handle(
                new ChangeTrackCommand(stranger.Id, track.Id, "Hijacked", [Genre.Jazz]),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            var stored = await StoredData.Tracks.Include(item => item.Tags).SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Original", stored.Title);
            Assert.Equal(Genre.Pop, Assert.Single(stored.Tags).Tag);
        }
    }
}
