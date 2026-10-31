using ErrorOr;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Services;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackStartSelectionTests
    {
        static PlayBackCommand Start(PlayBackContext context, PlayBackStart selection)
        {
            var operation = new StartPlayBackOperation(context, selection);

            return new PlayBackCommand(Guid.NewGuid(), 0, Guid.NewGuid(), operation);
        }

        [Fact]
        public void MissingTrack_ReturnsValidationWithoutChangingState()
        {
            var entry = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackContextType.Favorites);
            var state = new PlayBackState();
            var command = Start(new FavoritesPlayBackContext(), new TrackPlayBackStart(Guid.NewGuid()));

            var result = PlayBackQueue.Apply(state, command, [entry], DateTime.UtcNow);

            Assert.True(result.IsError);
            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
            Assert.Empty(state.Items);
            Assert.Null(state.CurrentEntryId);
        }

        [Fact]
        public void MissingSourceItem_ReturnsValidationForANonemptyContext()
        {
            var entry = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, PlayBackContextType.Playlist);
            var command = Start(new PlaylistPlayBackContext(Guid.NewGuid()), new SourceItemPlayBackStart(Guid.NewGuid()));

            var result = PlayBackQueue.Apply(new PlayBackState(), command, [entry], DateTime.UtcNow);

            Assert.True(result.IsError);
            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        }

        [Fact]
        public void SourceItem_SelectsTheExactOccurrenceOfADuplicateTrack()
        {
            var trackId = Guid.NewGuid();
            var first = new QueueEntry(Guid.NewGuid(), trackId, Guid.NewGuid(), 0, PlayBackContextType.Playlist);
            var secondSourceId = Guid.NewGuid();
            var second = new QueueEntry(Guid.NewGuid(), trackId, secondSourceId, 1, PlayBackContextType.Playlist);
            var state = new PlayBackState();
            var command = Start(new PlaylistPlayBackContext(Guid.NewGuid()), new SourceItemPlayBackStart(secondSourceId));

            var result = PlayBackQueue.Apply(state, command, [first, second], DateTime.UtcNow);

            Assert.False(result.IsError);
            Assert.Equal(second.Id, state.CurrentEntryId);
        }

        [Fact]
        public void Beginning_RejectsEmptyContextBeforeIndexing()
        {
            var command = Start(new FavoritesPlayBackContext(), new BeginningPlayBackStart());

            var result = PlayBackQueue.Apply(new PlayBackState(), command, [], DateTime.UtcNow);

            Assert.True(result.IsError);
            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        }
    }
}
