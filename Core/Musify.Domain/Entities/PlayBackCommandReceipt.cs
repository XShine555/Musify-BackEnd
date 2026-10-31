using System.ComponentModel.DataAnnotations;

namespace Musify.Domain.Entities
{
    public class PlayBackCommandReceipt
    {
        [Key]
        public string Id { get; set; } = "";

        public string Fingerprint { get; set; } = "";

        public DateTime CreatedAt { get; set; }
    }
}
