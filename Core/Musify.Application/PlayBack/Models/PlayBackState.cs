using Musify.Application.PlayBack.Models.Contexts;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Models
{
    public sealed class PlayBackState
    {
        public List<QueueEntry> Items { get; set; } = [];

        public Guid? CurrentEntryId { get; set; }

        public PlayBackContext? Context { get; set; }

        public bool Shuffle { get; set; }

        public PlayBackRepeatMode Repeat { get; set; } = PlayBackRepeatMode.Off;

        public bool IsAutoplayEnabled { get; set; } = true;

        public Guid? ActiveDeviceId { get; set; }

        public DateTime? UpdatedAt { get; set; }

        public double PositionSeconds { get; set; }

        public long PositionRevision { get; set; }

        public bool IsPlaying { get; set; }

        public int FindEntryIndex(Guid? entryId) => Items.FindIndex(entry => entry.Id == entryId);
    }
}
