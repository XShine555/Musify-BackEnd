namespace Musify.Domain.Entities
{
    public class PlayBackContextSelectionTrack
    {
        public long UserId { get; set; }

        public int Position { get; set; }

        public Guid TrackId { get; set; }
    }
}
