using Musify.Api.DataTransferObjects.Administration;
using Musify.Api.Validators.Administration;
using Musify.Domain.Entities.Administration;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Api.Tests.Validators
{
    public sealed class AdminRequestValidatorTests
    {
        readonly AdminChangeTrackRequestValidator _trackValidator = new AdminChangeTrackRequestValidator();

        readonly AdminChangePlayListRequestValidator _playListValidator = new AdminChangePlayListRequestValidator();

        readonly AdminChangeAlbumRequestValidator _albumValidator =
            new AdminChangeAlbumRequestValidator(TestClock.Create());

        readonly AdminDeletionRequestValidator _deletionValidator = new AdminDeletionRequestValidator();

        static AdminChangePlayListRequest PlayList(
            long ownerUserId = 1,
            string name = "Name",
            IReadOnlyList<Guid>? trackIds = null,
            string reason = "Reason") =>
            new AdminChangePlayListRequest(
                ownerUserId, name, null, PlaylistVisibility.Public, trackIds ?? [], reason);

        static AdminChangeAlbumRequest Album(
            string title = "Title",
            int? releaseYear = 2020,
            IReadOnlyList<Guid>? trackIds = null,
            string reason = "Reason") =>
            new AdminChangeAlbumRequest(1, title, null, releaseYear, trackIds ?? [], reason);

        [Fact]
        public void Track_ValidRequest_Passes()
        {
            var result = _trackValidator.Validate(new AdminChangeTrackRequest(1, "Title", [Genre.Rock], "Reason"));

            Assert.True(result.IsValid);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Track_BlankReason_Fails(string reason)
        {
            var result = _trackValidator.Validate(new AdminChangeTrackRequest(1, "Title", [Genre.Rock], reason));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangeTrackRequest.Reason));
        }

        [Fact]
        public void Track_ReasonOverMaxLength_Fails()
        {
            var reason = new string('a', AdminActivityFieldLimits.ReasonMaxLength + 1);

            var result = _trackValidator.Validate(new AdminChangeTrackRequest(1, "Title", [Genre.Rock], reason));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangeTrackRequest.Reason));
        }

        [Fact]
        public void Track_IncompatibleGenresAndMissingTitle_FailBothFields()
        {
            var result = _trackValidator.Validate(
                new AdminChangeTrackRequest(1, "", [Genre.Classical, Genre.Metal], "Reason"));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangeTrackRequest.Title));
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangeTrackRequest.Tags));
        }

        [Fact]
        public void PlayList_ValidRequest_Passes()
        {
            var result = _playListValidator.Validate(PlayList(trackIds: [Guid.NewGuid(), Guid.NewGuid()]));

            Assert.True(result.IsValid);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void PlayList_NonPositiveOwner_Fails(long ownerUserId)
        {
            var result = _playListValidator.Validate(PlayList(ownerUserId: ownerUserId));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangePlayListRequest.OwnerUserId));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void Track_NonPositiveOwner_Fails(long ownerUserId)
        {
            var result = _trackValidator.Validate(
                new AdminChangeTrackRequest(ownerUserId, "Title", [Genre.Rock], "Reason"));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangeTrackRequest.OwnerUserId));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void Album_NonPositiveOwner_Fails(long ownerUserId)
        {
            var result = _albumValidator.Validate(
                new AdminChangeAlbumRequest(ownerUserId, "Title", null, 2020, [], "Reason"));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangeAlbumRequest.OwnerUserId));
        }

        [Fact]
        public void PlayList_NameOverMaxLength_Fails()
        {
            var result = _playListValidator.Validate(PlayList(name: new string('a', 51)));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangePlayListRequest.Name));
        }

        [Fact]
        public void PlayList_DuplicatedTracks_Fails()
        {
            var trackId = Guid.NewGuid();

            var result = _playListValidator.Validate(PlayList(trackIds: [trackId, trackId]));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangePlayListRequest.TrackIds));
        }

        [Fact]
        public void PlayList_MissingTrackList_Fails()
        {
            var result = _playListValidator.Validate(
                new AdminChangePlayListRequest(1, "Name", null, PlaylistVisibility.Private, null!, "Reason"));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangePlayListRequest.TrackIds));
        }

        [Fact]
        public void PlayList_EmptyTrackId_Fails()
        {
            var result = _playListValidator.Validate(PlayList(trackIds: [Guid.Empty]));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangePlayListRequest.TrackIds));
        }

        [Fact]
        public void PlayList_UndefinedVisibility_Fails()
        {
            var result = _playListValidator.Validate(
                new AdminChangePlayListRequest(1, "Name", null, (PlaylistVisibility)99, [], "Reason"));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangePlayListRequest.Visibility));
        }

        [Fact]
        public void PlayList_BlankReason_Fails()
        {
            var result = _playListValidator.Validate(PlayList(reason: " "));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangePlayListRequest.Reason));
        }

        [Fact]
        public void Album_ValidRequest_Passes()
        {
            var result = _albumValidator.Validate(Album(trackIds: [Guid.NewGuid()]));

            Assert.True(result.IsValid);
        }

        [Fact]
        public void Album_NullReleaseYear_Passes()
        {
            var result = _albumValidator.Validate(Album(releaseYear: null));

            Assert.True(result.IsValid);
        }

        [Fact]
        public void Album_ReleaseYearBeforeTheFirstRecording_Fails()
        {
            var result = _albumValidator.Validate(Album(releaseYear: 1800));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangeAlbumRequest.ReleaseYear));
        }

        [Fact]
        public void Album_BlankTitleAndReason_FailBothFields()
        {
            var result = _albumValidator.Validate(Album(title: "", reason: ""));

            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangeAlbumRequest.Title));
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(AdminChangeAlbumRequest.Reason));
        }

        [Fact]
        public void Deletion_ReasonIsRequired()
        {
            Assert.True(_deletionValidator.Validate(new AdminDeletionRequest("Because")).IsValid);
            Assert.False(_deletionValidator.Validate(new AdminDeletionRequest("")).IsValid);
            Assert.False(_deletionValidator.Validate(new AdminDeletionRequest(null!)).IsValid);
        }
    }
}
