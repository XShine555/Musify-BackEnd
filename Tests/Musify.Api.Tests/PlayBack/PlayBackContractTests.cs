using System.Text.Json;
using System.Text.Json.Nodes;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Operations;
using Musify.Api.DataTransferObjects.PlayBack.Starts;
using Musify.Api.DataTransferObjects.PlayBack.Settings;
using Musify.Api.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Services;
using Musify.Domain.ValueObjects.PlayBack;
using Xunit;

namespace Musify.Api.Tests.PlayBack
{
    public sealed class PlayBackContractTests
    {
        static readonly Guid EntryId = Guid.Parse("11111111-1111-4111-8111-111111111111");
        static readonly Guid OtherId = Guid.Parse("22222222-2222-4222-8222-222222222222");

        public static IEnumerable<object[]> Operations()
        {
            yield return [new TakeOverPlayBackOperationRequest()];
            yield return [new TransferPlayBackOperationRequest(OtherId)];
            yield return [new NextPlayBackOperationRequest(EntryId)];
            yield return [new EndedPlayBackOperationRequest(EntryId)];
            yield return [new PreviousPlayBackOperationRequest()];
            yield return [new SelectPlayBackOperationRequest(EntryId)];
            yield return [new RemovePlayBackOperationRequest(EntryId)];
            yield return [new MovePlayBackOperationRequest(EntryId, OtherId)];
            yield return [new MoveToEndPlayBackOperationRequest(EntryId)];
            yield return [new ClearPlayBackOperationRequest()];
            yield return [new CheckpointPlayBackOperationRequest(EntryId, 42, IsPlaying: false)];
            yield return [new SeekPlayBackOperationRequest(EntryId, 42)];
            yield return [new SetPlayingPlayBackOperationRequest(EntryId, IsPlaying: true)];
            yield return [new SettingsPlayBackOperationRequest([
                new RepeatPlayBackSettingRequest(PlayBackRepeatMode.Track), new ShufflePlayBackSettingRequest(Shuffle: true)])];
            var contexts = new PlayBackContextDto[]
            {
                new PlaylistPlayBackContextDto(EntryId), new AlbumPlayBackContextDto(EntryId),
                new MixPlayBackContextDto(EntryId), new TrackPlayBackContextDto(EntryId),
                new FavoritesPlayBackContextDto(), new LibraryPlayBackContextDto(PlayBackLibrarySort.Newest),
                new SelectionPlayBackContextDto([OtherId, EntryId, OtherId])
            };
            foreach (var context in contexts)
            {
                yield return [new InsertPlayBackOperationRequest(context, QueuePlacement.Next)];
                yield return [new StartPlayBackOperationRequest(context, new BeginningPlayBackStartRequest(), Shuffle: true)];
            }
            yield return [new StartPlayBackOperationRequest(new TrackPlayBackContextDto(EntryId), new TrackPlayBackStartRequest(EntryId))];
            yield return [new StartPlayBackOperationRequest(new PlaylistPlayBackContextDto(EntryId), new SourceItemPlayBackStartRequest(OtherId))];
        }

        [Theory]
        [MemberData(nameof(Operations))]
        public void RequestMapping_PreservesIdentityAcrossHttpPropertyOrderAndFormatting(PlayBackOperationRequest operation)
        {
            var request = new PlayBackCommandRequest(EntryId, 7, OtherId, operation);
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                AllowOutOfOrderMetadataProperties = true,
                WriteIndented = true
            };
            var json = Assert.IsType<JsonObject>(JsonSerializer.SerializeToNode(request, options));
            var reordered = new JsonObject
            {
                ["operation"] = json["operation"]?.DeepClone(),
                ["deviceId"] = json["deviceId"]?.DeepClone(),
                ["expectedVersion"] = json["expectedVersion"]?.DeepClone(),
                ["commandId"] = json["commandId"]?.DeepClone()
            };
            var operationJson = Assert.IsType<JsonObject>(reordered["operation"]);
            var discriminator = operationJson["type"]?.DeepClone();
            operationJson.Remove("type");
            operationJson["type"] = discriminator;
            var restored = JsonSerializer.Deserialize<PlayBackCommandRequest>(reordered.ToJsonString(options), options);
            Assert.NotNull(restored);

            Assert.Equal(
                PlayBackCommandFingerPrint.Create(PlayBackRequestMapper.ToApplication(request)),
                PlayBackCommandFingerPrint.Create(PlayBackRequestMapper.ToApplication(restored)));
        }

        [Fact]
        public void ResponseMapping_DetachesQueueAndContextFromMutableApplicationState()
        {
            var ids = new List<Guid> { EntryId, OtherId };
            var state = new PlayBackState
            {
                Items = [new QueueEntry(EntryId, OtherId, null, 0, PlayBackEntryOrigin.Selection)],
                CurrentEntryId = EntryId,
                Context = new SelectionPlayBackContext(ids),
                Repeat = PlayBackRepeatMode.Track,
                IsPlaying = true,
                PositionSeconds = 42,
                PositionRevision = 3,
                ActiveDeviceId = OtherId
            };
            var response = PlayBackResponseMapper.ToResponse(state);
            state.Items.Clear();
            state.IsPlaying = false;
            ids.Clear();

            Assert.Single(response.Items);
            Assert.True(response.IsPlaying);
            Assert.Equal(2, Assert.IsType<SelectionPlayBackContextDto>(response.Context).TrackIds.Count);

            var json = JsonSerializer.Serialize(response, JsonSerializerOptions.Web);
            using var document = JsonDocument.Parse(json);
            Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("updatedAt").ValueKind);
            Assert.Equal("Track", document.RootElement.GetProperty("repeat").GetString());
            Assert.Equal("Selection", document.RootElement.GetProperty("context").GetProperty("type").GetString());

            var restored = JsonSerializer.Deserialize<PlayBackStateResponse>(json, JsonSerializerOptions.Web);
            Assert.NotNull(restored);
            Assert.Equal(42, restored.PositionSeconds);
            Assert.Equal(3, restored.PositionRevision);
            Assert.Equal(PlayBackEntryOrigin.Selection, Assert.Single(restored.Items).Origin);
        }
    }
}
