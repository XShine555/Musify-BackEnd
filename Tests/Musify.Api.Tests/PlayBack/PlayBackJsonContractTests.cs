using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Musify.Api.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Services;
using Musify.Domain.ValueObjects.PlayBack;
using Xunit;

namespace Musify.Api.Tests.PlayBack
{
    /// <summary>
    /// Pins the literal JSON that released clients send and read. The type names are part of the contract,
    /// so they are written out here instead of being taken from the code.
    /// </summary>
    public sealed class PlayBackJsonContractTests
    {
        const string EntryId = "11111111-1111-4111-8111-111111111111";

        const string OtherId = "22222222-2222-4222-8222-222222222222";

        static readonly Guid _entryId = Guid.Parse(EntryId);

        static readonly Guid _otherId = Guid.Parse(OtherId);

        static TheoryDataRow<string, PlayBackOperation> Row(string json, PlayBackOperation operation) =>
            new TheoryDataRow<string, PlayBackOperation>(json, operation);

        static TheoryDataRow<string, PlayBackOperation> StartRow(string contextJson, PlayBackContext context) =>
            Row(
                $$"""{"type":"Start","context":{{contextJson}},"start":{"type":"Beginning"},"shuffle":true}""",
                new StartPlayBackOperation(context, new BeginningPlayBackStart(), Shuffle: true));

        static TheoryDataRow<string, PlayBackOperation> SettingRow(string settingJson, PlayBackSetting setting) =>
            Row(
                $$"""{"type":"Settings","changes":[{{settingJson}}]}""",
                new SettingsPlayBackOperation([setting]));

        public static IEnumerable<TheoryDataRow<string, PlayBackOperation>> Requests()
        {
            yield return Row("""{"type":"TakeOver"}""", new TakeOverPlayBackOperation());
            yield return Row("""{"type":"Previous"}""", new PreviousPlayBackOperation());
            yield return Row("""{"type":"Clear"}""", new ClearPlayBackOperation());
            yield return Row(
                $$"""{"type":"Transfer","targetDeviceId":"{{OtherId}}"}""",
                new TransferPlayBackOperation(_otherId));
            yield return Row(
                $$"""{"type":"Next","expectedEntryId":"{{EntryId}}"}""",
                new NextPlayBackOperation(_entryId));
            yield return Row(
                $$"""{"type":"Ended","expectedEntryId":"{{EntryId}}"}""",
                new EndedPlayBackOperation(_entryId));
            yield return Row(
                $$"""{"type":"Select","entryId":"{{EntryId}}"}""",
                new SelectPlayBackOperation(_entryId));
            yield return Row(
                $$"""{"type":"Remove","entryId":"{{EntryId}}"}""",
                new RemovePlayBackOperation(_entryId));
            yield return Row(
                $$"""{"type":"Move","entryId":"{{EntryId}}","beforeEntryId":"{{OtherId}}"}""",
                new MovePlayBackOperation(_entryId, _otherId));
            yield return Row(
                $$"""{"type":"MoveToEnd","entryId":"{{EntryId}}"}""",
                new MoveToEndPlayBackOperation(_entryId));
            yield return Row(
                $$"""{"type":"Checkpoint","expectedEntryId":"{{EntryId}}","positionSeconds":42.25,"isPlaying":true}""",
                new CheckpointPlayBackOperation(_entryId, 42.25, IsPlaying: true));
            yield return Row(
                $$"""{"type":"Seek","expectedEntryId":"{{EntryId}}","positionSeconds":42.25}""",
                new SeekPlayBackOperation(_entryId, 42.25));
            yield return Row(
                $$"""{"type":"SetPlaying","expectedEntryId":"{{EntryId}}","isPlaying":true}""",
                new SetPlayingPlayBackOperation(_entryId, IsPlaying: true));
            yield return Row(
                """{"type":"Insert","context":{"type":"Favorites"},"placement":"Next"}""",
                new InsertPlayBackOperation(new FavoritesPlayBackContext(), QueuePlacement.Next));
            yield return Row(
                """{"type":"Insert","context":{"type":"Favorites"},"placement":"End"}""",
                new InsertPlayBackOperation(new FavoritesPlayBackContext(), QueuePlacement.End));

            yield return SettingRow(
                """{"type":"Shuffle","shuffle":true}""",
                new ShufflePlayBackSetting(Shuffle: true));
            yield return SettingRow(
                """{"type":"Repeat","repeat":"Track"}""",
                new RepeatPlayBackSetting(PlayBackRepeatMode.Track));
            yield return SettingRow(
                """{"type":"Autoplay","autoplay":true}""",
                new AutoplayPlayBackSetting(Autoplay: true));

            foreach (var context in Contexts())
                yield return StartRow(context.Data.Item1, context.Data.Item2);

            yield return Row(
                $$$"""{"type":"Start","context":{"type":"Track","id":"{{{EntryId}}}"},"start":{"type":"Track","trackId":"{{{OtherId}}}"}}""",
                new StartPlayBackOperation(
                    new TrackPlayBackContext(_entryId), new TrackPlayBackStart(_otherId), Shuffle: false));
            yield return Row(
                $$$"""{"type":"Start","context":{"type":"Library"},"start":{"type":"SourceItem","sourceItemId":"{{{OtherId}}}"}}""",
                new StartPlayBackOperation(
                    new LibraryPlayBackContext(PlayBackLibrarySort.Title), new SourceItemPlayBackStart(_otherId), Shuffle: false));
        }

        public static IEnumerable<TheoryDataRow<string, PlayBackContext>> Contexts()
        {
            yield return new TheoryDataRow<string, PlayBackContext>(
                $$"""{"type":"Playlist","id":"{{EntryId}}"}""", new PlayListPlayBackContext(_entryId));
            yield return new TheoryDataRow<string, PlayBackContext>(
                $$"""{"type":"Album","id":"{{EntryId}}"}""", new AlbumPlayBackContext(_entryId));
            yield return new TheoryDataRow<string, PlayBackContext>(
                $$"""{"type":"Mix","id":"{{EntryId}}"}""", new MixPlayBackContext(_entryId));
            yield return new TheoryDataRow<string, PlayBackContext>(
                $$"""{"type":"Track","id":"{{EntryId}}"}""", new TrackPlayBackContext(_entryId));
            yield return new TheoryDataRow<string, PlayBackContext>(
                """{"type":"Favorites"}""", new FavoritesPlayBackContext());
            yield return new TheoryDataRow<string, PlayBackContext>(
                """{"type":"Library","sort":"Newest"}""", new LibraryPlayBackContext(PlayBackLibrarySort.Newest));
            yield return new TheoryDataRow<string, PlayBackContext>(
                $$"""{"type":"Selection","trackIds":["{{OtherId}}","{{EntryId}}"]}""",
                new SelectionPlayBackContext([_otherId, _entryId]));
        }

        [Theory]
        [MemberData(nameof(Requests))]
        public async Task RequestJson_IsReadAsTheOperationItNames(string operationJson, PlayBackOperation expected)
        {
            var request = new DefaultHttpContext().Request;
            await using var body = new MemoryStream(Encoding.UTF8.GetBytes(
                $$"""{"commandId":"{{EntryId}}","expectedVersion":7,"deviceId":"{{OtherId}}","operation":{{operationJson}}}"""));
            request.Body = body;

            var result = await PlayBackCommandReader.ReadAsync(request, TestContext.Current.CancellationToken);

            var command = Assert.IsType<PlayBackCommand>(result.Value);
            Assert.IsType(expected.GetType(), command.Operation);
            Assert.Equal(
                PlayBackCommandFingerPrint.Create(new PlayBackCommand(_entryId, 7, _otherId, expected)),
                PlayBackCommandFingerPrint.Create(command));
        }

        [Theory]
        [MemberData(nameof(Contexts))]
        public void ContextJson_KeepsItsTypeNameAndFieldsInResponses(string expectedJson, PlayBackContext context)
        {
            var response = PlayBackResponseMapper.ToResponse(new PlayBackState { Context = context });

            using var document = JsonDocument.Parse(JsonSerializer.Serialize(response, JsonSerializerOptions.Web));

            Assert.Equal(expectedJson, document.RootElement.GetProperty("context").GetRawText());
        }
    }
}
