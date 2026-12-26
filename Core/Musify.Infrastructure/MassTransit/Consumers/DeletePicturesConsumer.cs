using System.Diagnostics.CodeAnalysis;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Domain.ValueObjects;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    /// <summary>
    /// Deletes pictures that were replaced, that failed to be processed or whose resource was deleted. The event is only
    /// delivered after that change is saved, so a file still in the database is in use and is kept.
    /// </summary>
    public class DeletePicturesConsumer(
        IDatabase database,
        IStorageService storageService,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration,
        AlbumConfiguration albumConfiguration,
        PlayListConfiguration playListConfiguration,
        ILogger<DeletePicturesConsumer> logger)
        : IConsumer<DeletePicturesEvent>
    {
        sealed record PictureKeyBuilders(
            Func<long, string, string> Original,
            Func<string, string> Small,
            Func<string, string> Medium,
            Func<string, string> Large);

        sealed class PictureNames
        {
            public string? Original { get; init; }

            public string? Small { get; init; }

            public string? Medium { get; init; }

            public string? Large { get; init; }
        }

        public async Task Consume(ConsumeContext<DeletePicturesEvent> consumeContext)
        {
            var message = consumeContext.Message;
            var cancellationToken = consumeContext.CancellationToken;
            var buildKey = GetKeyBuilders(message.Purpose);
            var keptNames = await GetKeptNamesAsync(message, cancellationToken);

            var keys = new List<string>();
            if (IsUnused(message.OriginalName, keptNames))
            {
                keys.AddRange(await OriginalFileKeys.FindAsync(
                    database,
                    message.OriginalKey,
                    message.OriginalName,
                    message.OwnerUserId,
                    buildKey.Original,
                    cancellationToken));
            }

            if (IsUnused(message.SmallName, keptNames))
                keys.Add(buildKey.Small(message.SmallName));

            if (IsUnused(message.MediumName, keptNames))
                keys.Add(buildKey.Medium(message.MediumName));

            if (IsUnused(message.LargeName, keptNames))
                keys.Add(buildKey.Large(message.LargeName));

            foreach (var key in keys)
            {
                await storageService.RemoveFileAsync(storageConfiguration.Bucket, key, cancellationToken);
                logger.LogInformation("Deleted unused picture {Key}", key);
            }
        }

        static bool IsUnused([NotNullWhen(returnValue: true)] string? name, HashSet<string?> keptNames) =>
            !string.IsNullOrEmpty(name) && !keptNames.Contains(name);

        PictureKeyBuilders GetKeyBuilders(UploadIntentPurpose purpose) => purpose switch
        {
            UploadIntentPurpose.TrackPicture => new PictureKeyBuilders(
                trackConfiguration.Routes.BuildOriginalPicturePath,
                trackConfiguration.Routes.BuildSmallPicturePath,
                trackConfiguration.Routes.BuildMediumPicturePath,
                trackConfiguration.Routes.BuildLargePicturePath),
            UploadIntentPurpose.AlbumPicture => new PictureKeyBuilders(
                albumConfiguration.Routes.BuildOriginalPicturePath,
                albumConfiguration.Routes.BuildSmallPicturePath,
                albumConfiguration.Routes.BuildMediumPicturePath,
                albumConfiguration.Routes.BuildLargePicturePath),
            UploadIntentPurpose.PlayListPicture => new PictureKeyBuilders(
                playListConfiguration.Routes.BuildOriginalPicturePath,
                playListConfiguration.Routes.BuildSmallPicturePath,
                playListConfiguration.Routes.BuildMediumPicturePath,
                playListConfiguration.Routes.BuildLargePicturePath),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "The purpose is not a picture.")
        };

        async Task<HashSet<string?>> GetKeptNamesAsync(DeletePicturesEvent message, CancellationToken cancellationToken)
        {
            string?[] names = [message.OriginalName, message.SmallName, message.MediumName, message.LargeName];

            var usedPictures = await GetStoredPictures(message.Purpose)
                .Where(pictures => names.Contains(pictures.Original)
                    || names.Contains(pictures.Small)
                    || names.Contains(pictures.Medium)
                    || names.Contains(pictures.Large))
                .ToListAsync(cancellationToken);

            var routes = trackConfiguration.Routes;
            string?[] defaultNames =
            [
                routes.PresetOriginalPicture,
                routes.PresetSmallPicture,
                routes.PresetMediumPicture,
                routes.PresetLargePicture
            ];

            return usedPictures
                .SelectMany(pictures => new[] { pictures.Original, pictures.Small, pictures.Medium, pictures.Large })
                .Concat(defaultNames)
                .ToHashSet();
        }

        // Each kind of resource has its own folders, so only the same kind can use the same file.
        IQueryable<PictureNames> GetStoredPictures(UploadIntentPurpose purpose) => purpose switch
        {
            UploadIntentPurpose.TrackPicture => database.Tracks.Select(track => new PictureNames
            {
                Original = track.Pictures.OriginalName,
                Small = track.Pictures.SmallName,
                Medium = track.Pictures.MediumName,
                Large = track.Pictures.LargeName
            }),
            UploadIntentPurpose.AlbumPicture => database.Albums.Select(album => new PictureNames
            {
                Original = album.Pictures == null ? null : album.Pictures.OriginalName,
                Small = album.Pictures == null ? null : album.Pictures.SmallName,
                Medium = album.Pictures == null ? null : album.Pictures.MediumName,
                Large = album.Pictures == null ? null : album.Pictures.LargeName
            }),
            UploadIntentPurpose.PlayListPicture => database.PlayLists.Select(playList => new PictureNames
            {
                Original = playList.Pictures == null ? null : playList.Pictures.OriginalName,
                Small = playList.Pictures == null ? null : playList.Pictures.SmallName,
                Medium = playList.Pictures == null ? null : playList.Pictures.MediumName,
                Large = playList.Pictures == null ? null : playList.Pictures.LargeName
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "The purpose is not a picture.")
        };
    }
}
