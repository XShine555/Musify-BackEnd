using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Domain.Entities.Uploads
{
    [Table("UploadIntents")]
    public class UploadIntent
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public required long UserId { get; set; }

        [Required, MaxLength(128)]
        public required string Bucket { get; set; }

        [Required, MaxLength(512)]
        public required string Key { get; set; }

        [Required, MaxLength(128)]
        public required string ObjectName { get; set; }

        [Required, MaxLength(128)]
        public required string ContentType { get; set; }

        public long? ExpectedSizeBytes { get; set; }

        [Required]
        public UploadIntentPurpose Purpose { get; set; }

        [Required]
        public UploadIntentStatus Status { get; set; } = UploadIntentStatus.Issued;

        /// <summary>
        /// Optimistic concurrency token. Every status transition must increment it through the intent methods.
        /// </summary>
        [ConcurrencyCheck]
        public int Version { get; set; }

        [Required]
        public DateTime ExpiresAt { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public bool IsConsumed => Status == UploadIntentStatus.Consumed;

        [NotMapped]
        public bool IsExpired => Status == UploadIntentStatus.Expired || ExpiresAt < DateTime.UtcNow;

        public void Consume()
        {
            if (Status != UploadIntentStatus.Issued)
            {
                throw new InvalidOperationException($"Upload intent {Id} cannot be consumed from status {Status}.");
            }

            Status = UploadIntentStatus.Consumed;
            Version++;
        }

        public void Expire()
        {
            if (Status != UploadIntentStatus.Issued)
            {
                throw new InvalidOperationException($"Upload intent {Id} cannot expire from status {Status}.");
            }

            Status = UploadIntentStatus.Expired;
            Version++;
        }

        /// <summary>
        /// Reverts a consumed intent after a failed workflow. The intent becomes Issued again,
        /// or Expired when its expiry time has already passed.
        /// </summary>
        public void RestoreAfterFailedConsumption(DateTime utcNow)
        {
            if (Status != UploadIntentStatus.Consumed)
            {
                throw new InvalidOperationException($"Upload intent {Id} cannot be restored from status {Status}.");
            }

            Status = ExpiresAt < utcNow ? UploadIntentStatus.Expired : UploadIntentStatus.Issued;
            Version++;
        }

        [ForeignKey(nameof(UserId))]
        public User User { get; set; } = null!;
    }
}
