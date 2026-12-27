using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class GetTracksQueryHandlerTests : HandlerTestBase
    {
        GetTracksQueryHandler CreateHandler() => new GetTracksQueryHandler(Database);

        [Fact]
        public async Task Handle_NoNameFilter_ReturnsEveryTrackAUserOwns()
        {
            var owner = TestEntities.User();
            var trackA = TestEntities.Track(owner, "Alpha");
            var trackB = TestEntities.Track(owner, "Beta");
            await SeedAsync(
                owner, trackA, trackB,
                new UserHasTrack { UserId = owner.Id, TrackId = trackA.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = trackB.Id });

            var result = await CreateHandler().Handle(new GetTracksQuery(Name: null, PageNumber: 1, PageSize: 10, RequestingUserId: null, Genre: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(2, result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().TotalItemCount);
            Assert.Equal(2, result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items.Count);
        }

        [Fact]
        public async Task Handle_NameFilter_ReturnsOnlyMatchingTracks()
        {
            var owner = TestEntities.User();
            var match = TestEntities.Track(owner, "Bohemian Rhapsody");
            var other = TestEntities.Track(owner, "Imagine");
            await SeedAsync(
                owner, match, other,
                new UserHasTrack { UserId = owner.Id, TrackId = match.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = other.Id });

            var result = await CreateHandler().Handle(new GetTracksQuery(Name: "rhapsody", PageNumber: 1, PageSize: 10, RequestingUserId: null, Genre: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var item = Assert.Single(result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items);
            Assert.Equal("Bohemian Rhapsody", item.Title);
        }

        [Theory]
        [InlineData("queen", new[] { "Under Pressure", "Radio Ga Ga" })]
        [InlineData("bowie", new[] { "Under Pressure" })]
        [InlineData("queen rock", new[] { "Under Pressure" })]
        [InlineData("synth-pop", new[] { "Radio Ga Ga" })]
        [InlineData("pressure - queen", new[] { "Under Pressure" })]
        [InlineData("queen jazz", new string[0])]
        [InlineData("prince", new string[0])]
        public async Task Handle_Search_MatchesEveryWordAgainstTitleAuthorsAndGenres(string search, string[] expected)
        {
            var queen = TestEntities.User(1, "Queen");
            var bowie = TestEntities.User(2, "David Bowie");
            var prince = TestEntities.User(3, "Prince");
            var pressure = TestEntities.Track(queen, "Under Pressure", tags: [Genre.Rock]);
            var radio = TestEntities.Track(queen, "Radio Ga Ga", tags: [Genre.Synthpop]);
            pressure.CreatedAt = radio.CreatedAt.AddDays(1);
            await SeedAsync(
                queen, bowie, prince, pressure, radio,
                new TrackCoAuthor
                {
                    TrackId = pressure.Id,
                    UserId = bowie.Id,
                    InvitedByUserId = queen.Id,
                    Status = CoAuthorStatus.Accepted,
                    InvitedAt = pressure.CreatedAt
                },
                new TrackCoAuthor
                {
                    TrackId = radio.Id,
                    UserId = prince.Id,
                    InvitedByUserId = queen.Id,
                    Status = CoAuthorStatus.Pending,
                    InvitedAt = radio.CreatedAt
                },
                new UserHasTrack { UserId = queen.Id, TrackId = pressure.Id },
                new UserHasTrack { UserId = queen.Id, TrackId = radio.Id });

            var result = await CreateHandler().Handle(new GetTracksQuery(search, 1, 10, null, Genre: null), TestContext.Current.CancellationToken);

            Assert.Equal(expected, result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items.Select(item => item.Title));
        }

        [Fact]
        public async Task Handle_Search_ListsTitleMatchesBeforeNewerGenreMatches()
        {
            var owner = TestEntities.User();
            var titled = TestEntities.Track(owner, "Jazz Night");
            var tagged = TestEntities.Track(owner, "Smooth", tags: [Genre.Jazz]);
            tagged.CreatedAt = titled.CreatedAt.AddDays(1);
            await SeedAsync(
                owner, titled, tagged,
                new UserHasTrack { UserId = owner.Id, TrackId = titled.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = tagged.Id });

            var result = await CreateHandler().Handle(new GetTracksQuery("jazz", 1, 10, null, Genre: null), TestContext.Current.CancellationToken);

            Assert.Equal(
                ["Jazz Night", "Smooth"],
                result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items.Select(item => item.Title));
        }

        [Fact]
        public async Task Handle_GenreFilter_ReturnsOnlyTracksWithThatTag()
        {
            var owner = TestEntities.User();
            var rock = TestEntities.Track(owner, "Loud", tags: [Genre.Rock, Genre.Indie]);
            var jazz = TestEntities.Track(owner, "Smooth", tags: [Genre.Jazz]);
            await SeedAsync(
                owner, rock, jazz,
                new UserHasTrack { UserId = owner.Id, TrackId = rock.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = jazz.Id });

            var result = await CreateHandler().Handle(new GetTracksQuery(null, 1, 10, null, Genre.Indie), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var item = Assert.Single(result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items);
            Assert.Equal("Loud", item.Title);
        }

        [Fact]
        public async Task Handle_Search_ReturnsTheClosestTitleFirstAndThenTheMostPlayed()
        {
            var owner = TestEntities.User(1, "Midnight Band");
            var exact = TestEntities.Track(owner, "Midnight");
            var prefix = TestEntities.Track(owner, "Midnight City");
            var contained = TestEntities.Track(owner, "After Midnight");
            var played = TestEntities.Track(owner, "Popular");
            var unplayed = TestEntities.Track(owner, "Unknown");
            Track[] tracks = [unplayed, played, contained, prefix, exact];
            await SeedAsync(
            [
                owner,
                .. tracks,
                .. tracks.Select(track => new UserHasTrack { UserId = owner.Id, TrackId = track.Id }),
                TestEntities.ListeningHistory(owner.Id, played.Id),
                TestEntities.ListeningHistory(owner.Id, unplayed.Id, isCounted: false)
            ]);

            var result = await CreateHandler().Handle(
                new GetTracksQuery("midnight", PageNumber: 1, PageSize: 10, RequestingUserId: null, Genre: null),
                TestContext.Current.CancellationToken);

            Assert.Equal(
                ["Midnight", "Midnight City", "After Midnight", "Popular", "Unknown"],
                result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items.Select(item => item.Title));
        }
    }
}
