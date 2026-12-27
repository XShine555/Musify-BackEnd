using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackStartSelectionTests
    {
        readonly PlayBackQueue _queue = new PlayBackQueue(TestConfigurations.PlayBack());

        static PlayBackCommand Start(PlayBackContext context, PlayBackStart selection)
        {
            var operation = new StartPlayBackOperation(context, selection, Shuffle: false);

            return new PlayBackCommand(Guid.NewGuid(), 0, Guid.NewGuid(), operation);
        }

        [Fact]
        public void MissingTrack_ReturnsValidationWithoutChangingState()
        {
            var entry = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Favorites);
            var state = new PlayBackState();
            var command = Start(new FavoritesPlayBackContext(), new TrackPlayBackStart(Guid.NewGuid()));

            var result = _queue.Apply(state, command, [entry], TestClock.Now, isActiveDeviceOnline: false);

            result.AssertError<IAppError>();
            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
            Assert.Empty(state.Items);
            Assert.Null(state.CurrentEntryId);
        }

        [Fact]
        public void MissingSourceItem_ReturnsValidationForANonemptyContext()
        {
            var entry = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, PlayBackEntryOrigin.Playlist);
            var command = Start(new PlayListPlayBackContext(Guid.NewGuid()), new SourceItemPlayBackStart(Guid.NewGuid()));

            var result = _queue.Apply(new PlayBackState(), command, [entry], TestClock.Now, isActiveDeviceOnline: false);

            result.AssertError<IAppError>();
            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public void SourceItem_SelectsTheExactOccurrenceOfADuplicateTrack()
        {
            var trackId = Guid.NewGuid();
            var first = new QueueEntry(Guid.NewGuid(), trackId, Guid.NewGuid(), 0, PlayBackEntryOrigin.Playlist);
            var secondSourceId = Guid.NewGuid();
            var second = new QueueEntry(Guid.NewGuid(), trackId, secondSourceId, 1, PlayBackEntryOrigin.Playlist);
            var state = new PlayBackState();
            var command = Start(new PlayListPlayBackContext(Guid.NewGuid()), new SourceItemPlayBackStart(secondSourceId));

            var result = _queue.Apply(state, command, [first, second], TestClock.Now, isActiveDeviceOnline: false);

            result.AssertSuccess();
            Assert.Equal(second.Id, state.CurrentEntryId);
        }

        [Fact]
        public void Beginning_RejectsEmptyContextBeforeIndexing()
        {
            var command = Start(new FavoritesPlayBackContext(), new BeginningPlayBackStart());

            var result = _queue.Apply(new PlayBackState(), command, [], TestClock.Now, isActiveDeviceOnline: false);

            result.AssertError<IAppError>();
            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }
    }
}
