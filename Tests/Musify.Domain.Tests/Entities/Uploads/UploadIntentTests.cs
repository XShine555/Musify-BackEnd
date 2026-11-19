using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Domain.Tests.Entities.Uploads
{
    public sealed class UploadIntentTests
    {
        static UploadIntent CreateIntent(DateTime? expiresAt = null) => new UploadIntent()
        {
            CreatedAt = TestClock.Now,
            UserId = 1,
            Bucket = "bucket",
            Key = "key",
            ObjectName = "object.webp",
            ContentType = "image/webp",
            Purpose = UploadIntentPurpose.TrackPicture,
            ExpiresAt = expiresAt ?? TestClock.Now.AddMinutes(5)
        };

        [Fact]
        public void Consume_IssuedIntent_MarksConsumedAndIncrementsVersion()
        {
            var intent = CreateIntent();

            intent.Consume();

            Assert.Equal(UploadIntentStatus.Consumed, intent.Status);
            Assert.Equal(1, intent.Version);
        }

        [Fact]
        public void Consume_AlreadyConsumedIntent_Throws()
        {
            var intent = CreateIntent();
            intent.Consume();

            Assert.Throws<InvalidOperationException>(intent.Consume);
            Assert.Equal(1, intent.Version);
        }

        [Fact]
        public void Expire_IssuedIntent_MarksExpiredAndIncrementsVersion()
        {
            var intent = CreateIntent();

            intent.Expire();

            Assert.Equal(UploadIntentStatus.Expired, intent.Status);
            Assert.Equal(1, intent.Version);
        }

        [Fact]
        public void Expire_ConsumedIntent_Throws()
        {
            var intent = CreateIntent();
            intent.Consume();

            Assert.Throws<InvalidOperationException>(intent.Expire);
        }

        [Fact]
        public void RestoreAfterFailedConsumption_NotYetExpired_ReturnsToIssued()
        {
            var intent = CreateIntent();
            intent.Consume();

            intent.RestoreAfterFailedConsumption(TestClock.Now);

            Assert.Equal(UploadIntentStatus.Issued, intent.Status);
            Assert.Equal(2, intent.Version);
        }

        [Fact]
        public void RestoreAfterFailedConsumption_PastExpiry_BecomesExpired()
        {
            var intent = CreateIntent(TestClock.Now.AddMinutes(-1));
            intent.Consume();

            intent.RestoreAfterFailedConsumption(TestClock.Now);

            Assert.Equal(UploadIntentStatus.Expired, intent.Status);
        }

        [Fact]
        public void RestoreAfterFailedConsumption_IssuedIntent_Throws()
        {
            var intent = CreateIntent();

            Assert.Throws<InvalidOperationException>(() => intent.RestoreAfterFailedConsumption(TestClock.Now));
        }
    }
}
