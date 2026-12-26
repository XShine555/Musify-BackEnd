using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.Validators.PlayLists;
using Musify.Api.Validators.Tracks;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Api.Tests.Validators
{
    public sealed class CreateRequestValidatorsTests
    {
        [Theory]
        [InlineData(Genre.Pop, true)]
        [InlineData((Genre)999, false)]
        public void CreateTrack_AcceptsOnlyKnownGenres(Genre genre, bool isValid)
        {
            var result = new CreateTrackRequestValidator().Validate(
                new CreateTrackRequest("Title", Guid.NewGuid(), Guid.NewGuid(), [genre], IsExplicit: false));

            Assert.Equal(isValid, result.IsValid);
        }

        [Theory]
        [InlineData(PlaylistVisibility.Public, true)]
        [InlineData((PlaylistVisibility)99, false)]
        public void CreatePlayList_AcceptsOnlyKnownVisibilities(PlaylistVisibility visibility, bool isValid)
        {
            var result = new CreatePlayListRequestValidator().Validate(
                new CreatePlayListRequest("Name", null, null, visibility));

            Assert.Equal(isValid, result.IsValid);
        }
    }
}
