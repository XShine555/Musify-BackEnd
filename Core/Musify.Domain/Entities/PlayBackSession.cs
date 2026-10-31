using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Musify.Domain.Entities
{
    public class PlayBackSession
    {
        [Key, DatabaseGenerated(DatabaseGeneratedOption.None) ]
        public long UserId { get; set; }

        [ConcurrencyCheck]
        public long Version { get; set; }

        public string State { get; set; } = "{}";
    }
}
