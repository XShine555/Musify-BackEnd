using System.Text.Json;
using Musify.Api.Authentication;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;

namespace Musify.Api.Endpoints
{
    public static class PlayBackEventStream
    {
        static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        public static async Task WriteAsync(
            HttpContext context,
            PlayBackService playbackService,
            CurrentUser currentUser,
            CancellationToken cancellationToken)
        {
            context.Response.ContentType = "text/event-stream";
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["X-Accel-Buffering"] = "no";

            long lastSentVersion = -1;
            var unchangedChecks = 0;

            // Database polling makes notifications independent of the API instance handling a command.
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

            try
            {
                do
                {
                    var currentVersion = await playbackService.GetVersionAsync(
                        currentUser.RequiredId,
                        cancellationToken);

                    if (currentVersion != lastSentVersion)
                    {
                        var snapshot = await playbackService.GetAsync(currentUser.RequiredId, cancellationToken);

                        await WriteSnapshotAsync(context.Response, snapshot, cancellationToken);
                        lastSentVersion = snapshot.Version;
                    }
                    else if (++unchangedChecks % 15 == 0)
                    {
                        await context.Response.WriteAsync(": heartbeat\n\n", cancellationToken);
                        await context.Response.Body.FlushAsync(cancellationToken);
                    }
                }
                while (await timer.WaitForNextTickAsync(cancellationToken));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Disconnecting the client cancels both the periodic wait and response writes.
            }
        }

        static async Task WriteSnapshotAsync(
            HttpResponse response,
            PlayBackSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            var serializedSnapshot = JsonSerializer.Serialize(snapshot, JsonOptions);
            var serverEvent = $"id: {snapshot.Version}\ndata: {serializedSnapshot}\n\n";

            await response.WriteAsync(serverEvent, cancellationToken);
            await response.Body.FlushAsync(cancellationToken);
        }
    }
}
