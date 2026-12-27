using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.PlayLists.Services;
using Musify.Application.Tracks.Services;
using Musify.Tests.Shared;

namespace Musify.Application.Tests.TestSupport
{
    public static class TestCoAuthorRemovers
    {
        public static TrackCoAuthorRemover CreateTrack(IDatabase database) => new TrackCoAuthorRemover(
            database,
            new NotificationPublisher(database, TestClock.Create()),
            NullLogger<TrackCoAuthorRemover>.Instance);

        public static PlayListCoAuthorRemover CreatePlayList(IDatabase database) => new PlayListCoAuthorRemover(
            database,
            new NotificationPublisher(database, TestClock.Create()),
            NullLogger<PlayListCoAuthorRemover>.Instance);
    }
}
