using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Musify.Api.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Starts;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    public sealed class PlayBackCommandReaderTests
    {
        static async Task<ErrorOr.ErrorOr<PlayBackCommand>> ReadAsync(JsonObject body)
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

        [Fact]
        public async Task SpecificOperation_RequiresOnlyItsOwnFields()
        {
            var entryId = Guid.NewGuid();
            var result = await ReadAsync(Envelope(new JsonObject
            {
                ["type"] = "Next",
                ["expectedEntryId"] = entryId
            }));

            Assert.False(result.IsError);
            Assert.Equal(entryId, ((NextPlayBackOperation)result.Value.Operation).ExpectedEntryId);
        }

        [Fact]
        public async Task MissingOrNullRequiredField_IsRejected()
        {
            var missingEntry = await ReadAsync(Envelope(new JsonObject { ["type"] = "Next" }));
            Assert.True(missingEntry.IsError);

            var nullContext = await ReadAsync(Envelope(new JsonObject
            {
                ["type"] = "Start",
                ["context"] = null,
                ["start"] = new JsonObject { ["type"] = "Beginning" }
            }));
            Assert.True(nullContext.IsError);
        }

        [Fact]
        public async Task UnrelatedFields_AndUnknownOperations_AreRejected()
        {
            var extraField = await ReadAsync(Envelope(new JsonObject { ["type"] = "Clear", ["repeat"] = "Track" }));
            Assert.True(extraField.IsError);

            var unknown = await ReadAsync(Envelope(new JsonObject { ["type"] = "Unknown" }));
            Assert.True(unknown.IsError);
        }

        [Fact]
        public async Task LegacyStart_IsTranslatedToSpecificContextAndStartSelection()
        {
            var trackId = Guid.NewGuid();
            var body = Envelope(new JsonObject());
            body.Remove("operation");
            body["type"] = "Start";
            body["context"] = new JsonObject
            {
                ["type"] = "Track",
                ["id"] = trackId,
                ["trackIds"] = null,
                ["sort"] = "Title"
            };
            body["trackId"] = trackId;

            var result = await ReadAsync(body);

            Assert.False(result.IsError);
            var start = (StartPlayBackOperation)result.Value.Operation;
            Assert.Equal(trackId, ((TrackPlayBackContext)start.Context).Id);
            Assert.Equal(trackId, ((TrackPlayBackStart)start.Start).TrackId);
        }

        [Fact]
        public async Task LegacyPartialCheckpoint_MapsToExplicitPlayingOperation()
        {
            var body = Envelope(new JsonObject());
            body.Remove("operation");
            body["type"] = "Checkpoint";
            body["expectedEntryId"] = Guid.NewGuid();
            body["isPlaying"] = false;

            var result = await ReadAsync(body);

            Assert.False(result.IsError);
            Assert.Equal(PlayBackCommandType.SetPlaying, result.Value.Operation.Type);
            Assert.False(((SetPlayingPlayBackOperation)result.Value.Operation).IsPlaying);
        }
    }
}
