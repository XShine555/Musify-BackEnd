using MassTransit.Courier.Contracts;
using Musify.Application.Configuration;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.RoutingSlip;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    /// <summary>The originals stay in the folder of the user who owned the resource when they were uploaded.</summary>
    public sealed class OriginalFileDeletionTests
    {
        static readonly ApplicationStorageConfiguration _storage = new ApplicationStorageConfiguration { Bucket = "bucket" };

        readonly User _uploader = TestEntities.User(1, "uploader");

        readonly User _newOwner = TestEntities.User(2, "new-owner");

        CancellationToken Token => TestContext.Current.CancellationToken;

        static string[] GetRemovedKeys(RoutingSlip slip, string activityName) =>
            slip.Itinerary
                .Where(activity => activity.Name == activityName)
                .Select(activity => activity.Arguments["key"].ToString() ?? string.Empty)
                .ToArray();

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task TransferredTrack_DeletesItsOriginalsWhereTheyWereUploaded(bool hasStoredKeys)
        {
            await using var database = await TestDatabase.CreateAsync();
            var track = TestEntities.Track(_newOwner);
            var pictureKey = "uploads/1/Tracks/OriginalPictures/original.webp";
            var audioKey = "uploads/1/Tracks/OriginalAudios/original.mp3";
            if (hasStoredKeys)
            {
                track.Pictures.OriginalKey = pictureKey;
                track.Audio.OriginalKey = audioKey;
            }

            database.AddRange(
                _uploader,
                track,
                TestEntities.UploadIntent(_uploader.Id, UploadIntentPurpose.TrackPicture, objectName: "original.webp"),
                TestEntities.UploadIntent(_uploader.Id, UploadIntentPurpose.TrackAudio, objectName: "original.mp3"));
            await database.SaveChangesAsync(Token);

            var slip = (await new DeleteTrackRoutingSlipBuilder(database, new TrackConfiguration(), _storage)
                .BuildAsync(track.Id, _newOwner.Id, correlationId: null, Token)).Build();

            Assert.Contains(pictureKey, GetRemovedKeys(slip, ActivityNames.RemoveTrackOriginalPicture));
            Assert.Contains(audioKey, GetRemovedKeys(slip, ActivityNames.RemoveTrackOriginalAudio));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task TransferredPlayList_DeletesItsOriginalWhereItWasUploaded(bool hasStoredKey)
        {
            await using var database = await TestDatabase.CreateAsync();
            var playList = TestEntities.PlayList(_newOwner.Id);
            var pictureKey = "uploads/1/PlayLists/OriginalPictures/original.webp";
            Assert.NotNull(playList.Pictures);
            if (hasStoredKey)
                playList.Pictures.OriginalKey = pictureKey;

            database.AddRange(
                _uploader,
                _newOwner,
                playList,
                TestEntities.UploadIntent(_uploader.Id, UploadIntentPurpose.PlayListPicture, objectName: "original.webp"));
            await database.SaveChangesAsync(Token);

            var slip = (await new DeletePlayListRoutingSlipBuilder(database, new PlayListConfiguration(), _storage)
                .BuildAsync(playList.Id, _newOwner.Id, correlationId: null, Token)).Build();

            Assert.Contains(pictureKey, GetRemovedKeys(slip, ActivityNames.RemovePlayListOriginalPicture));
        }
    }
}
