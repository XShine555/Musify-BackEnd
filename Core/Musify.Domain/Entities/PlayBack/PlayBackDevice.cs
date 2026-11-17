using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Domain.Entities.PlayBack
{
    [Table("PlayBackDevices")]
    public class PlayBackDevice
    {
        public const int NameMaxLength = 100;

        [Required]
        public long UserId { get; set; }

        [Required]
        public Guid DeviceId { get; set; }

        [Required]
        [MaxLength(NameMaxLength)]
        public required string Name { get; set; }

        [Required]
        public PlayBackDeviceType Type { get; set; }

        [Required]
        public DateTime ConnectedAt { get; set; }

        [Required]
        public DateTime LastSeenAt { get; set; }
    }
}
