using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Musify.Api.Tests.TestSupport
{
    /// <summary>
    /// A device connected to the playback hub over a web socket, with the SignalR JSON protocol.
    /// Messages are read in the order the server sent them.
    /// </summary>
    public sealed class HubTestClient : IAsyncDisposable
    {
        const char RecordSeparator = '\u001e';

        const int InvocationMessage = 1;

        const int CompletionMessage = 3;

        const int PingMessage = 6;

        const int CloseMessage = 7;

        static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        readonly WebSocket _socket;

        readonly CancellationToken _cancellationToken;

        readonly Queue<string> _pendingRecords = new Queue<string>();

        readonly StringBuilder _partialRecord = new StringBuilder();

        int _lastInvocationId;

        HubTestClient(WebSocket socket, CancellationToken cancellationToken)
        {
            _socket = socket;
            _cancellationToken = cancellationToken;
        }

        public static Task<HubTestClient> ConnectAsync(ApiTestFixture fixture, long userId, CancellationToken cancellationToken) =>
            ConnectAsync(fixture, userId.ToString(CultureInfo.InvariantCulture), cancellationToken);

        public static async Task<HubTestClient> ConnectAsync(ApiTestFixture fixture, string userId, CancellationToken cancellationToken)
        {
            var webSocketClient = fixture.Server.CreateWebSocketClient();
            webSocketClient.ConfigureRequest = request => request.Headers[FakeAuthenticationHandler.UserIdHeader] = userId;
            var socket = await webSocketClient.ConnectAsync(new Uri("ws://localhost/playback/hub"), cancellationToken);

            var client = new HubTestClient(socket, cancellationToken);
            await client.SendAsync(new { protocol = "json", version = 1 });
            var handshake = await client.ReadRecordAsync();
            if (handshake != "{}")
                throw new InvalidOperationException($"The hub rejected the handshake: {handshake}");

            return client;
        }

        /// <summary>Reads the next event and fails when it is not the expected one.</summary>
        public async Task<JsonElement> ReadEventAsync(string target)
        {
            var message = await ReadMessageAsync();
            if (message.GetProperty("type").GetInt32() != InvocationMessage || message.GetProperty("target").GetString() != target)
                throw new InvalidOperationException($"Expected the event {target} but received: {message}");

            return message.GetProperty("arguments");
        }

        /// <summary>Calls a hub method and returns its error, or null when it succeeded.</summary>
        public async Task<string?> InvokeAsync(string target, object argument)
        {
            _lastInvocationId++;
            await SendAsync(new
            {
                type = InvocationMessage,
                invocationId = _lastInvocationId.ToString(CultureInfo.InvariantCulture),
                target,
                arguments = new[] { argument }
            });

            var message = await ReadMessageAsync();
            if (message.GetProperty("type").GetInt32() != CompletionMessage)
                throw new InvalidOperationException($"Expected the result of {target} but received: {message}");

            return message.TryGetProperty("error", out var error) ? error.GetString() : null;
        }

        /// <summary>True when the next message closes the connection.</summary>
        public async Task<bool> IsClosedByServerAsync()
        {
            var message = await ReadMessageAsync();

            return message.GetProperty("type").GetInt32() == CloseMessage;
        }

        async Task SendAsync(object message)
        {
            var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message, _jsonOptions) + RecordSeparator);
            await _socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, _cancellationToken);
        }

        async Task<JsonElement> ReadMessageAsync()
        {
            while (true)
            {
                var message = JsonSerializer.Deserialize<JsonElement>(await ReadRecordAsync());
                if (message.GetProperty("type").GetInt32() != PingMessage)
                    return message;
            }
        }

        async Task<string> ReadRecordAsync()
        {
            var buffer = new byte[4096];
            while (_pendingRecords.Count == 0)
            {
                var received = await _socket.ReceiveAsync(buffer, _cancellationToken);
                if (received.MessageType == WebSocketMessageType.Close)
                    throw new InvalidOperationException("The hub closed the connection.");

                foreach (var character in Encoding.UTF8.GetString(buffer, 0, received.Count))
                {
                    if (character != RecordSeparator)
                    {
                        _partialRecord.Append(character);
                        continue;
                    }

                    _pendingRecords.Enqueue(_partialRecord.ToString());
                    _partialRecord.Clear();
                }
            }

            return _pendingRecords.Dequeue();
        }

        public ValueTask DisposeAsync()
        {
            _socket.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
