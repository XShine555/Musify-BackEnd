using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Musify.Api.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.Shared.Results;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    public sealed class PlayBackCommandReaderTests
    {
        static async Task<PlayBackCommandReadResult> ReadAsync(JsonObject body)
        {
            var context = new DefaultHttpContext();
            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(body.ToJsonString()));
            context.Request.Body = stream;

            return await PlayBackCommandReader.ReadAsync(context.Request, TestContext.Current.CancellationToken);
        }

        static JsonObject Envelope(JsonObject operation)
        {
            return new JsonObject
            {
                ["commandId"] = Guid.NewGuid(),
                ["expectedVersion"] = 0,
                ["deviceId"] = Guid.NewGuid(),
                ["operation"] = operation
            };
        }

        [Theory]
        [InlineData("commandId", "\"00000000-0000-0000-0000-000000000000\"")]
        [InlineData("deviceId", "\"00000000-0000-0000-0000-000000000000\"")]
        [InlineData("expectedVersion", "-1")]
        public async Task InvalidEnvelopeField_IsRejected(string field, string value)
        {
            var body = Envelope(new JsonObject { ["type"] = "Clear" });
            body[field] = JsonNode.Parse(value);

            Assert.True((await ReadAsync(body)).Value is IAppError);
        }

        [Theory]
        [InlineData("""{"type":"Seek","expectedEntryId":"3f17b352-2fa8-4cf0-93f0-a10c7e2c3a84","positionSeconds":-1}""")]
        [InlineData("""{"type":"Start","context":{"type":"Track","id":"00000000-0000-0000-0000-000000000000"},"start":{"type":"Beginning"}}""")]
        [InlineData("""{"type":"Start","context":{"type":"Library","sort":"None"},"start":{"type":"Beginning"}}""")]
        [InlineData("""{"type":"Insert","context":{"type":"Favorites"},"placement":"None"}""")]
        [InlineData("""{"type":"Settings","changes":[null]}""")]
        [InlineData("""{"type":"Settings","changes":[{"type":"Autoplay","autoplay":false}]}""")]
        [InlineData("""{"type":"Settings","changes":[{"type":"Shuffle","shuffle":true},{"type":"Shuffle","shuffle":false}]}""")]
        [InlineData("""{"type":"Settings","changes":[{"type":"Shuffle","shuffle":true},{"type":"Repeat","repeat":99}]}""")]
        public async Task InvalidOperationFields_AreRejected(string operation)
        {
            var body = Envelope(Assert.IsType<JsonObject>(JsonNode.Parse(operation)));

            Assert.True((await ReadAsync(body)).Value is IAppError);
        }

        [Fact]
        public async Task SpecificOperation_RequiresOnlyItsOwnFields()
        {
            var entryId = Guid.NewGuid();
            var result = await ReadAsync(Envelope(new JsonObject
            {
                ["type"] = "Next",
                ["expectedEntryId"] = entryId
            }));

            Assert.False(result.Value is IAppError);
            Assert.Equal(entryId, ((NextPlayBackOperation)((PlayBackCommand)(result.Value!)).Operation).ExpectedEntryId);
        }

        [Fact]
        public async Task Transfer_RequiresATargetDevice_AndMapsItsId()
        {
            var targetDeviceId = Guid.NewGuid();
            var valid = await ReadAsync(Envelope(new JsonObject
            {
                ["type"] = "Transfer",
                ["targetDeviceId"] = targetDeviceId
            }));
            var empty = await ReadAsync(Envelope(new JsonObject
            {
                ["type"] = "Transfer",
                ["targetDeviceId"] = Guid.Empty
            }));
            var missing = await ReadAsync(Envelope(new JsonObject { ["type"] = "Transfer" }));

            Assert.False(valid.Value is IAppError);
            Assert.Equal(targetDeviceId, ((TransferPlayBackOperation)((PlayBackCommand)(valid.Value!)).Operation).TargetDeviceId);
            Assert.True(empty.Value is IAppError);
            Assert.True(missing.Value is IAppError);
        }

        [Fact]
        public async Task MissingOrNullRequiredField_IsRejected()
        {
            var missingEntry = await ReadAsync(Envelope(new JsonObject { ["type"] = "Next" }));
            Assert.True(missingEntry.Value is IAppError);

            var nullContext = await ReadAsync(Envelope(new JsonObject
            {
                ["type"] = "Start",
                ["context"] = null,
                ["start"] = new JsonObject { ["type"] = "Beginning" }
            }));
            Assert.True(nullContext.Value is IAppError);
        }

        [Fact]
        public async Task UnrelatedFields_AndUnknownOperations_AreRejected()
        {
            var extraField = await ReadAsync(Envelope(new JsonObject { ["type"] = "Clear", ["repeat"] = "Track" }));
            Assert.True(extraField.Value is IAppError);

            var unknown = await ReadAsync(Envelope(new JsonObject { ["type"] = "Unknown" }));
            Assert.True(unknown.Value is IAppError);
        }

        [Theory]
        [InlineData("Clear")]
        [InlineData("Start")]
        [InlineData("Checkpoint")]
        [InlineData("takeover")]
        public async Task FlatCommandFormat_IsRejected(string type)
        {
            var body = Envelope(new JsonObject());
            body.Remove("operation");
            body["type"] = type;

            Assert.True((await ReadAsync(body)).Value is IAppError);
        }

        [Fact]
        public async Task FlatFieldsAlongsideOperation_AreRejected()
        {
            var body = Envelope(new JsonObject { ["type"] = "Clear" });
            body["type"] = "Clear";

            Assert.True((await ReadAsync(body)).Value is IAppError);
        }
    }
}
