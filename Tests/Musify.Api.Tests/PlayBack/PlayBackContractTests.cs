using System.Text.Json;
using System.Text.Json.Nodes;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Operations;
using Musify.Api.DataTransferObjects.PlayBack.Settings;
using Musify.Api.DataTransferObjects.PlayBack.Starts;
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
        static readonly Guid _entryId = Guid.Parse("11111111-1111-4111-8111-111111111111");

        static readonly Guid _otherId = Guid.Parse("22222222-2222-4222-8222-222222222222");

        public static IEnumerable<object[]> Operations()
        {
            yield return [new TakeOverPlayBackOperationRequest()];
            yield return [new TransferPlayBackOperationRequest(_otherId)];
            yield return [new NextPlayBackOperationRequest(_entryId)];
            yield return [new EndedPlayBackOperationRequest(_entryId)];
            yield return [new PreviousPlayBackOperationRequest()];
            yield return [new SelectPlayBackOperationRequest(_entryId)];
            yield return [new RemovePlayBackOperationRequest(_entryId)];
            yield return [new MovePlayBackOperationRequest(_entryId, _otherId)];
            yield return [new MoveToEndPlayBackOperationRequest(_entryId)];
            yield return [new ClearPlayBackOperationRequest()];
            yield return [new CheckpointPlayBackOperationRequest(_entryId, 42, IsPlaying: false)];
            yield return [new SeekPlayBackOperationRequest(_entryId, 42)];
            yield return [new SetPlayingPlayBackOperationRequest(_entryId, IsPlaying: true)];
            yield return [new SettingsPlayBackOperationRequest([new AutoplayPlayBackSettingRequest(Autoplay: false)])];
            yield return [new SettingsPlayBackOperationRequest([
                new RepeatPlayBackSettingRequest(PlayBackRepeatMode.Track), new ShufflePlayBackSettingRequest(Shuffle: true)])];
            var contexts = new PlayBackContextDto[]
            {
                new PlaylistPlayBackContextDto(_entryId), new AlbumPlayBackContextDto(_entryId),
                new MixPlayBackContextDto(_entryId), new TrackPlayBackContextDto(_entryId),
                new FavoritesPlayBackContextDto(), new LibraryPlayBackContextDto(PlayBackLibrarySort.Newest),
                new SelectionPlayBackContextDto([_otherId, _entryId, _otherId])
            };
            foreach (var context in contexts)
            {
                yield return [new InsertPlayBackOperationRequest(context, QueuePlacement.Next)];
                yield return [new StartPlayBackOperationRequest(context, new BeginningPlayBackStartRequest(), Shuffle: true)];
            }

            yield return [new StartPlayBackOperationRequest(new TrackPlayBackContextDto(_entryId), new TrackPlayBackStartRequest(_entryId))];
            yield return [new StartPlayBackOperationRequest(new PlaylistPlayBackContextDto(_entryId), new SourceItemPlayBackStartRequest(_otherId))];
        }

        [Theory]
        [MemberData(nameof(Operations))]
        public void RequestMapping_PreservesIdentityAcrossHttpPropertyOrderAndFormatting(PlayBackOperationRequest operation)
        {
            var request = new PlayBackCommandRequest(_entryId, 7, _otherId, operation);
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
                PlayBackCommandFingerprint.Create(PlayBackRequestMapper.ToApplication(request)),
                PlayBackCommandFingerprint.Create(PlayBackRequestMapper.ToApplication(restored)));
        }

        [Fact]
        public void ResponseMapping_DetachesQueueAndContextFromMutableApplicationState()
        {
            var ids = new List<Guid> { _entryId, _otherId };
            var state = new PlayBackState
            {
                Items = [new QueueEntry(_entryId, _otherId, null, 0, PlayBackEntryOrigin.Selection)],
                CurrentEntryId = _entryId,
                Context = new SelectionPlayBackContext(ids),
                Repeat = PlayBackRepeatMode.Track,
                IsPlaying = true,
                PositionSeconds = 42,
                PositionRevision = 3,
                ActiveDeviceId = _otherId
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

        [Theory]
        [InlineData(PlayBackQueueSection.Context, "Context", false)]
        [InlineData(PlayBackQueueSection.Manual, "Manual", true)]
        [InlineData(PlayBackQueueSection.Autoplay, "Autoplay", false)]
        public void EntrySection_IsAnAddedField_AndKeepsTheFieldsOlderClientsRead(
            PlayBackQueueSection section,
            string expectedSection,
            bool expectedPriority)
        {
            var state = new PlayBackState
            {
                Items = [new QueueEntry(_entryId, _otherId, null, 0, PlayBackEntryOrigin.Track) { Section = section }]
            };

            var json = JsonSerializer.Serialize(PlayBackResponseMapper.ToResponse(state), JsonSerializerOptions.Web);

            using var document = JsonDocument.Parse(json);
            var entry = document.RootElement.GetProperty("items")[0];
            Assert.Equal(expectedSection, entry.GetProperty("section").GetString());
            Assert.Equal(expectedPriority, entry.GetProperty("isPriority").GetBoolean());
            Assert.Equal("Track", entry.GetProperty("origin").GetString());
            Assert.True(document.RootElement.GetProperty("isAutoplayEnabled").GetBoolean());
        }
    }
}
