using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Contexts;

namespace Musify.Application.PlayBack.Models
{
    public sealed class PlayBackState
    {
        public List<QueueEntry> Items { get; set; } = [];

        public Guid? CurrentEntryId { get; set; }

        public PlayBackContext? Context { get; set; }

        public bool Shuffle { get; set; }

        public RepeatMode Repeat { get; set; } = RepeatMode.Off;

        public Guid? ActiveDeviceId { get; set; }

        public DateTime UpdatedAt { get; set; }

        public double PositionSeconds { get; set; }

        public bool IsPlaying { get; set; }
    }
}
