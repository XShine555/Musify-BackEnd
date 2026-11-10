using System.Globalization;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Services;
using Musify.Domain.ValueObjects.PlayBack;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackCommandFingerprintTests
    {
        static readonly Guid CommandId = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");
        static readonly Guid DeviceId = Guid.Parse("ffeeddcc-bbaa-9988-7766-554433221100");
        static readonly Guid EntryId = Guid.Parse("11111111-1111-4111-8111-111111111111");
        static readonly Guid OtherId = Guid.Parse("22222222-2222-4222-8222-222222222222");

        static PlayBackCommand Command(PlayBackOperation operation) => new(CommandId, 7, DeviceId, operation);

        // Expected values were independently computed from the documented byte format with Node.js crypto.
        public static IEnumerable<object[]> KnownOperations()
        {
            yield return [new StartPlayBackOperation(new SelectionPlayBackContext([EntryId, OtherId, EntryId]), new BeginningPlayBackStart(), Shuffle: false),
                "v1:5E103DF164080747EE7564CE97DCD31D849B6B4EDF62CD38D908AD24537A970C"];
            yield return [new TakeOverPlayBackOperation(),
                "v1:4F427C323B3EE70A0169FFB7AB972D0894EC56E2CB67441E97E066B2341CD278"];
            yield return [new PreviousPlayBackOperation(),
                "v1:7CE68DF8718E59A772DD41AAF1434D42A55459B6F75B845E61DD87C4B45A2E43"];
            yield return [new ClearPlayBackOperation(),
                "v1:F111B71A0BCE1B57955C296B781319B2C5C852F2CDB25B2315C2B33788569CEB"];
            yield return [new NextPlayBackOperation(EntryId),
                "v1:E0EBBF6F9F39E6F60618F16FD86B028B3FF51FA738D3985B4CDB2EFD79D86166"];
            yield return [new EndedPlayBackOperation(EntryId),
                "v1:7FE74A74437C38237B44605C0583ACCC03AEEF7C930DDDC18B65F1B976C360B1"];
            yield return [new SelectPlayBackOperation(EntryId),
                "v1:6F4EBFF638D8E963CBF0B4E5CEA324199731BA91C5ED2F9DA0AE3091DA4144EF"];
            yield return [new RemovePlayBackOperation(EntryId),
                "v1:DAA791486ED82F4EACE71CC733F626085096A5B19A04F5016DA7B311896EFE46"];
            yield return [new MoveToEndPlayBackOperation(EntryId),
                "v1:3007C31AC8B80236A0F72B942A1B1B45F262582DADC3C3603BB72325A0F3B744"];
            yield return [new MovePlayBackOperation(EntryId, OtherId),
                "v1:F6B58BCE323FE91654AC3FBE8938A1AD51E3AE90E8982E6FD5BB0787B1DB76A5"];
            yield return [new InsertPlayBackOperation(new FavoritesPlayBackContext(), QueuePlacement.Next),
                "v1:6A192629C26EE7FEA77B6546FCBE23D66A34278CC67A134033E8E5403D4F6DD3"];
            yield return [new InsertPlayBackOperation(new FavoritesPlayBackContext(), QueuePlacement.End),
                "v1:9B921B8B87A23F0F9BE48DF03D8E9A2CCDEBC51FB0816FA0DAAAC130150CC3B8"];
            yield return [new CheckpointPlayBackOperation(EntryId, 42.25, IsPlaying: false),
                "v1:FB28D076CE514425D40D60FFE4F5BB27A4F174834D12B2608A35C1C8D10F9FEE"];
            yield return [new SeekPlayBackOperation(EntryId, 42.25),
                "v1:599CA0E5E27954A65774D6C13B48F7B4D19BC5524E70A24D92281C1569584B75"];
            yield return [new SetPlayingPlayBackOperation(EntryId, IsPlaying: true),
                "v1:22AA491BCAE3E8A7BDA237D097B7C69AA5DC59C059BDCF8B08B8665C502DB666"];
            yield return [new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Track), new ShufflePlayBackSetting(Shuffle: true)]),
                "v1:20C2C718203FC90B17503B2D11D7FF04D9E0DDB5C533B5E665A5FDAE537D5E49"];
            yield return [new StartPlayBackOperation(new PlaylistPlayBackContext(EntryId), new BeginningPlayBackStart()),
                "v1:9162E18AB79B72932C4A4C6451185AB04613475D870B86A76DB09BDFED7A1141"];
            yield return [new StartPlayBackOperation(new AlbumPlayBackContext(EntryId), new BeginningPlayBackStart()),
                "v1:7F8F8B4601F81053893634643FE4482A502662F0CBCB97A52E061FF4DB3458D0"];
            yield return [new StartPlayBackOperation(new MixPlayBackContext(EntryId), new BeginningPlayBackStart()),
                "v1:94262FBC3BB6BEB38EE856596BABDF08F7C3AE970D9144396CB2D74BDFC2C089"];
            yield return [new StartPlayBackOperation(new TrackPlayBackContext(EntryId), new BeginningPlayBackStart()),
                "v1:7F49F9A968E1D247AAEFA626C3C6AD217E01CB56D9A501C14349FAE1C1C0A867"];
            yield return [new StartPlayBackOperation(new FavoritesPlayBackContext(), new BeginningPlayBackStart()),
                "v1:A9D86A3CB0DEDA4012BF5DCC15A3D440323EA63F76571DE7088FCC5573592301"];
            yield return [new StartPlayBackOperation(new LibraryPlayBackContext(PlayBackLibrarySort.Title), new BeginningPlayBackStart()),
                "v1:F6E994F842595299A16287CA78697847E5F1A1D661083904685E6EEB6EF608AB"];
            yield return [new StartPlayBackOperation(new LibraryPlayBackContext(PlayBackLibrarySort.Newest), new BeginningPlayBackStart()),
                "v1:3A27747FB22BB8E83185E94BE3625C3EB1521C3F3CB49D0CF3880CC4084462E5"];
            yield return [new StartPlayBackOperation(new TrackPlayBackContext(EntryId), new TrackPlayBackStart(OtherId)),
                "v1:3D0BCCBB198B60F050C16C21BD24EEC4EA1C5C2BA42E32D6E757518A3CE47BB4"];
            yield return [new StartPlayBackOperation(new PlaylistPlayBackContext(EntryId), new SourceItemPlayBackStart(OtherId)),
                "v1:59E4CEDF6E06C054AE8EEE2587B124E9692592BBA28360F60AE450D81CA0ACD5"];
            yield return [new StartPlayBackOperation(new SelectionPlayBackContext([EntryId, OtherId, EntryId]), new BeginningPlayBackStart(), Shuffle: true),
                "v1:695453764B64492F030A5CCF97475D6D29706D161F74F6322CEE641FC2668083"];
            yield return [new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Off)]),
                "v1:212A52B985530997289C1914A9FE7995BA25DD3014639379737DAC29028B9496"];
            yield return [new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Track)]),
                "v1:C611C46579C8DF445A8138365192E08BE8D5B4FFFD12AC4D0F2F30736993AEB6"];
            yield return [new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: false)]),
                "v1:F3B3367B889B5B6519AD70D8383EAA91392D7B708630EF7012FE6C44C74069BC"];
            yield return [new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true)]),
                "v1:8077DEE97B14AD9BB2E84623C8BAE32F6A2449D28C37A5B70C99AE07D0780628"];
            yield return [new SeekPlayBackOperation(EntryId, 0),
                "v1:AFBE0EB4E87742E189AE9BE486015527384ED2C270373BD09AB5A978998F11AB"];
            yield return [new SeekPlayBackOperation(EntryId, double.Epsilon),
                "v1:03999905627B25975D6BB7CBF0DEACB7248CE4EEBA27F304DE84CCD55CB8760D"];
            yield return [new SeekPlayBackOperation(EntryId, double.MaxValue),
                "v1:07FECA676F596E112AE4D07EE251B0C8B78037D89C99D93A4B55916994C07697"];
        }

        [Theory]
        [MemberData(nameof(KnownOperations))]
        public void CanonicalEncoding_MatchesFixedSha256Vectors(PlayBackOperation operation, string expected)
        {
            Assert.Equal(expected, PlayBackCommandFingerPrint.Create(Command(operation)));
        }

        [Fact]
        public void CommandIdentityVersionAndDevice_ArePartOfTheFingerprint()
        {
            var command = Command(new ClearPlayBackOperation());
            var fingerprint = PlayBackCommandFingerPrint.Create(command);

            Assert.NotEqual(fingerprint, PlayBackCommandFingerPrint.Create(command with { CommandId = OtherId }));
            Assert.NotEqual(fingerprint, PlayBackCommandFingerPrint.Create(command with { DeviceId = OtherId }));
            Assert.NotEqual(fingerprint, PlayBackCommandFingerPrint.Create(command with { ExpectedVersion = 8 }));
        }

        [Fact]
        public void OrderedSelections_PreserveOrderAndDuplicateOccurrences()
        {
            var command = Command(new StartPlayBackOperation(
                new SelectionPlayBackContext([EntryId, OtherId, EntryId]), new BeginningPlayBackStart()));
            var fingerprint = PlayBackCommandFingerPrint.Create(command);
            var reordered = new StartPlayBackOperation(
                new SelectionPlayBackContext([EntryId, EntryId, OtherId]), new BeginningPlayBackStart());
            var deduplicated = new StartPlayBackOperation(
                new SelectionPlayBackContext([EntryId, OtherId]), new BeginningPlayBackStart());

            Assert.NotEqual(fingerprint, PlayBackCommandFingerPrint.Create(command with { Operation = reordered }));
            Assert.NotEqual(fingerprint, PlayBackCommandFingerPrint.Create(command with { Operation = deduplicated }));
        }

        [Fact]
        public void Settings_PreservePayloadValuesAndChangeOrder()
        {
            var command = Command(new SettingsPlayBackOperation([
                new RepeatPlayBackSetting(PlayBackRepeatMode.Track), new ShufflePlayBackSetting(Shuffle: true)]));
            var fingerprint = PlayBackCommandFingerPrint.Create(command);
            var reversed = new SettingsPlayBackOperation([
                new ShufflePlayBackSetting(Shuffle: true), new RepeatPlayBackSetting(PlayBackRepeatMode.Track)]);
            var changed = new SettingsPlayBackOperation([
                new RepeatPlayBackSetting(PlayBackRepeatMode.Off), new ShufflePlayBackSetting(Shuffle: true)]);

            Assert.NotEqual(fingerprint, PlayBackCommandFingerPrint.Create(command with { Operation = reversed }));
            Assert.NotEqual(fingerprint, PlayBackCommandFingerPrint.Create(command with { Operation = changed }));
        }

        [Fact]
        public void Encoding_IsIndependentOfTheCurrentCulture()
        {
            var command = Command(new SeekPlayBackOperation(EntryId, 1234.5678));
            var expected = PlayBackCommandFingerPrint.Create(command);
            var original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                Assert.Equal(expected, PlayBackCommandFingerPrint.Create(command));
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        [Fact]
        public void Position_NormalizesNegativeZero_AndPreservesFractionalPrecision()
        {
            var zero = Command(new SeekPlayBackOperation(EntryId, 0));
            var negativeZero = Command(new SeekPlayBackOperation(EntryId, BitConverter.Int64BitsToDouble(long.MinValue)));
            Assert.Equal(PlayBackCommandFingerPrint.Create(zero), PlayBackCommandFingerPrint.Create(negativeZero));

            var position = Command(new SeekPlayBackOperation(EntryId, 42.25));
            var nextPosition = Command(new SeekPlayBackOperation(EntryId, Math.BitIncrement(42.25)));
            Assert.NotEqual(PlayBackCommandFingerPrint.Create(position), PlayBackCommandFingerPrint.Create(nextPosition));
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        [InlineData(-1)]
        public void InvalidPositions_AreRejected(double position)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlayBackCommandFingerPrint.Create(Command(new SeekPlayBackOperation(EntryId, position))));
        }

        [Fact]
        public void UnsupportedEnumValues_AreRejectedInsteadOfBeingEncodedAsNumbers()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayBackCommandFingerPrint.Create(Command(
                new InsertPlayBackOperation(new FavoritesPlayBackContext(), (QueuePlacement)99))));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayBackCommandFingerPrint.Create(Command(
                new StartPlayBackOperation(new LibraryPlayBackContext((PlayBackLibrarySort)99), new BeginningPlayBackStart()))));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayBackCommandFingerPrint.Create(Command(
                new SettingsPlayBackOperation([new RepeatPlayBackSetting((PlayBackRepeatMode)99)]))));
        }
    }
}
