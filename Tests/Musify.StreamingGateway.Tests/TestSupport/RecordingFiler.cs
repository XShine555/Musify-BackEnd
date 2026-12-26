using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;

namespace Musify.StreamingGateway.Tests.TestSupport
{
    /// <summary>Stands in for the storage filer, which serves whatever it is asked for, and records the requests.</summary>
    public sealed class RecordingFiler : IAsyncDisposable
    {
        readonly WebApplication _application;

        readonly ConcurrentQueue<ForwardedRequest> _requests = new ConcurrentQueue<ForwardedRequest>();

        RecordingFiler()
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            _application = builder.Build();
            _application.Run(context =>
            {
                // The raw target, because the server already decodes and normalizes the path.
                var target = context.Features.GetRequiredFeature<IHttpRequestFeature>().RawTarget;
                _requests.Enqueue(new ForwardedRequest(target, context.Request.Headers.Range.ToString()));
                return Task.CompletedTask;
            });
        }

        public string Address => _application.Urls.Single();

        public IReadOnlyCollection<ForwardedRequest> Requests => _requests;

        public static async Task<RecordingFiler> StartAsync()
        {
            var filer = new RecordingFiler();
            await filer._application.StartAsync();
            return filer;
        }

        public ValueTask DisposeAsync() => _application.DisposeAsync();
    }
}
