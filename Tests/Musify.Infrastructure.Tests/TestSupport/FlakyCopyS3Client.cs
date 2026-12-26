using System.Collections.Concurrent;
using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace Musify.Infrastructure.Tests.TestSupport
{
    /// <summary>Uses the real test storage, except for the first copy of the keys that a test chooses.</summary>
    public sealed class FlakyCopyS3Client(string serviceUrl)
        : AmazonS3Client(InfrastructureTestFixture.S3AccessKey, InfrastructureTestFixture.S3SecretKey,
            new AmazonS3Config { ServiceURL = serviceUrl, ForcePathStyle = true, UseHttp = true })
    {
        readonly ConcurrentDictionary<string, int> _copyAttempts = new ConcurrentDictionary<string, int>();

        readonly ConcurrentDictionary<string, bool> _failOnce = new ConcurrentDictionary<string, bool>();

        public void FailFirstCopyOf(string sourceKey) => _failOnce[sourceKey] = true;

        public int GetCopyAttempts(string sourceKey) => _copyAttempts.GetValueOrDefault(sourceKey);

        public override Task<CopyObjectResponse> CopyObjectAsync(CopyObjectRequest request, CancellationToken cancellationToken)
        {
            _copyAttempts.AddOrUpdate(request.SourceKey, 1, (_, attempts) => attempts + 1);

            if (_failOnce.TryRemove(request.SourceKey, out _))
            {
                throw new AmazonS3Exception("Transient test failure.", ErrorType.Receiver,
                    "ServiceUnavailable", "test-request", HttpStatusCode.ServiceUnavailable);
            }

            return base.CopyObjectAsync(request, cancellationToken);
        }
    }
}
