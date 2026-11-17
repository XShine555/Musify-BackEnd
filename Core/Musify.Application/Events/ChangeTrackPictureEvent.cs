using Musify.Application.Shared;

﻿namespace Musify.Application.Events
{
    public record ChangeTrackPictureEvent(
        Guid TrackId,
        string Bucket,
        string SourceKey,
        ImageSize Small,
        ImageSize Medium,
        ImageSize Large);
}