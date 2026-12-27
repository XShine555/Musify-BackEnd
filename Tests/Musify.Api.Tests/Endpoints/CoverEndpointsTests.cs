using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using NSubstitute;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class CoverEndpointsTests(ApiTestFixture fixture)
    {
        readonly User _owner = new User
        {
            Id = Random.Shared.NextInt64(1, long.MaxValue),
            Name = "cover-owner",
            NormalizedName = "COVER-OWNER"
        };

        // The storage of the fixture is shared, so each test reads files of its own.
        readonly string _fileName = $"{Guid.NewGuid()}.webp";

        readonly byte[] _content = [1, 2, 3];

        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task SeedAsync(object resource)
        {
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            database.AddRange(_owner, resource);
            await database.SaveChangesAsync(Token);
        }

        Track CreateTrack()
        {
            var track = new Track { Title = "Track", NormalizedTitle = "TRACK", OwnerUserId = _owner.Id, Owner = _owner };
            track.Pictures.MediumName = _fileName;

            return track;
        }

        CoverPictures CreatePictures() => new CoverPictures
        {
            OriginalName = "original.webp",
            SmallName = "small.webp",
            MediumName = _fileName,
            LargeName = "large.webp"
        };

        void StoreFile() =>
            fixture.StorageService
                .TryGetFileAsync(
                    Arg.Any<string>(),
                    Arg.Is<string>(key => key.EndsWith("/" + _fileName, StringComparison.Ordinal)),
                    Arg.Any<CancellationToken>())
                .Returns(_ => new MemoryStream(_content));

        async Task AssertCoverAsync(HttpClient client, string path, bool isPublic)
        {
            using var response = await client.GetAsync(path, Token);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(isPublic, response.Headers.CacheControl?.Public);
            Assert.Equal(!isPublic, response.Headers.CacheControl?.Private);
            Assert.Equal(_content, await response.Content.ReadAsByteArrayAsync(Token));
        }

        [Fact]
        public async Task GetTrackCover_ReturnsTheRequestedSize()
        {
            var track = CreateTrack();
            await SeedAsync(track);
            StoreFile();

            await AssertCoverAsync(
                fixture.CreateAnonymousClient(), $"/tracks/{track.Id}/cover?size=medium", isPublic: true);
        }

        [Fact]
        public async Task GetAlbumCover_ReturnsTheRequestedSize()
        {
            var album = new Album
            {
                Title = "Album",
                NormalizedTitle = "ALBUM",
                OwnerUserId = _owner.Id,
                Pictures = CreatePictures()
            };
            await SeedAsync(album);
            StoreFile();

            await AssertCoverAsync(
                fixture.CreateAnonymousClient(), $"/albums/{album.Id}/cover?size=medium", isPublic: true);
        }

        [Fact]
        public async Task GetPlayListCover_OfAPrivatePlayList_IsOnlyForItsOwnerAndNotForSharedCaches()
        {
            var playList = new PlayList
            {
                UserId = _owner.Id,
                Name = "Playlist",
                NormalizedName = "PLAYLIST",
                Visibility = PlaylistVisibility.Private,
                Pictures = CreatePictures()
            };
            await SeedAsync(playList);
            StoreFile();
            var path = $"/playlists/{playList.Id}/cover?size=medium";

            await AssertCoverAsync(fixture.CreateAuthenticatedClient(_owner.Id), path, isPublic: false);

            using var anonymousResponse = await fixture.CreateAnonymousClient().GetAsync(path, Token);
            Assert.Equal(HttpStatusCode.NotFound, anonymousResponse.StatusCode);
        }

        [Fact]
        public async Task GetTrackCover_WhoseFileIsMissing_ReturnsNotFound()
        {
            var track = CreateTrack();
            await SeedAsync(track);
            fixture.StorageService
                .TryGetFileAsync(Arg.Any<string>(), Arg.Is<string>(key => key.EndsWith(_fileName)), Arg.Any<CancellationToken>())
                .Returns((Stream?)null);

            using var response = await fixture.CreateAnonymousClient().GetAsync($"/tracks/{track.Id}/cover", Token);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }
}
