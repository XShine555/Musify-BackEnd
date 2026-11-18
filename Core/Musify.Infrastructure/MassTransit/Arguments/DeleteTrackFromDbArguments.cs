namespace Musify.Infrastructure.MassTransit.Arguments
{
    record DeleteTrackFromDbArguments(
        Guid TrackId);
}
