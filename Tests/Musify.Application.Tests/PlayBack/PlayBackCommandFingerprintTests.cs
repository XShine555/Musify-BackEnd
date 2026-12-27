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
        static readonly Guid _commandId = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");

        static readonly Guid _deviceId = Guid.Parse("ffeeddcc-bbaa-9988-7766-554433221100");

        static readonly Guid _entryId = Guid.Parse("11111111-1111-4111-8111-111111111111");

        static readonly Guid _otherId = Guid.Parse("22222222-2222-4222-8222-222222222222");

        static PlayBackCommand Command(PlayBackOperation operation) => new PlayBackCommand(_commandId, 7, _deviceId, operation);

        // Expected values were independently computed from the documented byte format with PowerShell SHA-256.
        public static IEnumerable<object[]> KnownOperations()
        {
            yield return [new StartPlayBackOperation(new SelectionPlayBackContext([_entryId, _otherId, _entryId]), new BeginningPlayBackStart(), Shuffle: false),
                "v1:D5F50F210390C04B22175B2958374AB59A79D305095B418E628B9B506C0D5472"];
            yield return [new TakeOverPlayBackOperation(),
                "v1:56B866C2A65E6FB439DE50F60A24B5254A58097B92345BC3F6ED4C3556F39350"];
            yield return [new TransferPlayBackOperation(_otherId),
                "v1:B68D09A98574C9059CB55182D9C282CA71B60C0D68FD2D1466D7738C7701EE4C"];
            yield return [new PreviousPlayBackOperation(),
                "v1:B5E2F759B35B3489BD9B1B000F2A6FDDF2A28DD581CFBBBA9E5E1464F26E7F43"];
            yield return [new ClearPlayBackOperation(),
                "v3:A11A9A06241A109D7C1FBE559F539BB903570079139FA33965837270CE04D62C"];
            yield return [new NextPlayBackOperation(_entryId),
                "v1:BA83BE1DB1221E67E6AB29B1C7FAA1A2BCCB181F76E6C45A91A6E4F439B688E8"];
            yield return [new EndedPlayBackOperation(_entryId),
                "v1:CFB43D76946C42F6F565DC53E127F9C12DB1A7B983F048703BBA39A3E650AE25"];
            yield return [new SelectPlayBackOperation(_entryId),
                "v1:2933D333F707DB61C1F93AF47364B63973F8913227E27E8B80892AA87AEF7016"];
            yield return [new RemovePlayBackOperation(_entryId),
                "v1:52D38B27D3B4E944DCAA2A5FA42B232638AEE9553A7DBE631EE7A9E8826D76CF"];
            yield return [new MoveToEndPlayBackOperation(_entryId),
                "v1:4B32F083A1D64EEA580A66FF2EA3C9EBA2C942D42ED5A02FB12DDD0BE47A4DAB"];
            yield return [new MovePlayBackOperation(_entryId, _otherId),
                "v1:99616AB61A38D86FEB774EE7322C8AB7B382F988FE3511C70F912BD5FBD73DB8"];
            yield return [new InsertPlayBackOperation(new FavoritesPlayBackContext(), QueuePlacement.Next),
                "v1:D91411CC3BADC3B320090B725C88FAF161AE1CE61D76AAD24E9B6640B761AFE2"];
            yield return [new InsertPlayBackOperation(new FavoritesPlayBackContext(), QueuePlacement.End),
                "v3:100DA4DCC3A54016CA2F739FD528C2A81386E4439923172F6184968BB346B47F"];
            yield return [new CheckpointPlayBackOperation(_entryId, 42.25, IsPlaying: false),
                "v1:6EA907B4FD87D27164EF16A119D0A492DDD384437F36C4235B3001C5745BA889"];
            yield return [new SeekPlayBackOperation(_entryId, 42.25),
                "v1:FD4383D62F540209AA15D2ECDC4BF76A0931FA693D44EC89EAD0183F02937246"];
            yield return [new SetPlayingPlayBackOperation(_entryId, IsPlaying: true),
                "v1:44FE87489D9E475850E581E86538C222ED8E16EFAF7DFE0E5A43AAB4B1B56BB5"];
            yield return [new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Track), new ShufflePlayBackSetting(Shuffle: true)]),
                "v2:3936F1A13D37EF3C5949620BFD32C8C6124E31C5F0EE793CA25E69BE0E5181C4"];
            yield return [new StartPlayBackOperation(new PlayListPlayBackContext(_entryId), new BeginningPlayBackStart(), Shuffle: false),
                "v1:905677BB3D224EE00A6341BE3FE4212A513104DABF5DBCA716B688921E1D2675"];
            yield return [new StartPlayBackOperation(new AlbumPlayBackContext(_entryId), new BeginningPlayBackStart(), Shuffle: false),
                "v1:2F6EFE37B0A175333DE12A744D1B8D807856228D3FC6F5D4984EC6C38BFDF669"];
            yield return [new StartPlayBackOperation(new MixPlayBackContext(_entryId), new BeginningPlayBackStart(), Shuffle: false),
                "v1:BCE68155B97A3C76F49C40590E792E3BD27C2226EE5BD73665B11DF2A34338B7"];
            yield return [new StartPlayBackOperation(new TrackPlayBackContext(_entryId), new BeginningPlayBackStart(), Shuffle: false),
                "v1:AE2E6E393008AE0FA5BD615F5C0BD00A7DB5F1C0CAC90E5B47703C60CD0541AA"];
            yield return [new StartPlayBackOperation(new FavoritesPlayBackContext(), new BeginningPlayBackStart(), Shuffle: false),
                "v1:85607BE91DE113C3DF00203319F4D2E0B0DF3C5E69A6BAF1C82514BA3FB428B9"];
            yield return [new StartPlayBackOperation(new LibraryPlayBackContext(PlayBackLibrarySort.Title), new BeginningPlayBackStart(), Shuffle: false),
                "v1:FBA87E716A0EFC93967A05AE867D91DDB77A8596ECB185917D8E6CDC08F5E50E"];
            yield return [new StartPlayBackOperation(new LibraryPlayBackContext(PlayBackLibrarySort.Newest), new BeginningPlayBackStart(), Shuffle: false),
                "v1:AFD1ABEA6FC47915E345C196D03B7C62E0FCA296BE0C70E7539FFC5A517B40A0"];
            yield return [new StartPlayBackOperation(new TrackPlayBackContext(_entryId), new TrackPlayBackStart(_otherId), Shuffle: false),
                "v1:7C25C38C38BCD14E0D93D94099A6883A0C06EDD4D91CD84C4AC9501583D6D4F4"];
            yield return [new StartPlayBackOperation(new PlayListPlayBackContext(_entryId), new SourceItemPlayBackStart(_otherId), Shuffle: false),
                "v1:198F51BCA6D50BEB8308C8686421E3947FFDEA465A8B466731EAEAFC277E144B"];
            yield return [new StartPlayBackOperation(new SelectionPlayBackContext([_entryId, _otherId, _entryId]), new BeginningPlayBackStart(), Shuffle: true),
                "v1:032A74AF1291069BB7325A9856E861AD3BAACC08EBD76457D4DAD02C8C2516C5"];
            yield return [new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Off)]),
                "v1:EB7900E7DE3ECB53D2E217E4FDBE87CFE3E9B1EAB0585723465CE95E7D108D71"];
            yield return [new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Track)]),
                "v1:B2C30F49D4214427B1122AF4E411E088A6CD2EEE43C41CEC891F984A1B09621A"];
            yield return [new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: false)]),
                "v1:5D59D8970BD267B7D0FE5E4EC6BFAAECEDFBB527B33DDA60ACF9DB17CA2CB932"];
            yield return [new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true)]),
                "v1:C71E6E46DA28C39E76DA3A8A52C6EA915898A228D3932E9C547A1F43F757113D"];
            yield return [new SettingsPlayBackOperation([new AutoplayPlayBackSetting(Autoplay: false)]),
                "v1:90CA80CDE6D88ED19A697B1638A9C23334E41C9E17DACA5C9BA2148C52382974"];
            yield return [new SettingsPlayBackOperation([new AutoplayPlayBackSetting(Autoplay: true)]),
                "v1:DA18925644EF52BCB6647A1AA677CEF8C091AA9AFCA1CE8367D5EF03F6B76D42"];
            yield return [new SeekPlayBackOperation(_entryId, 0),
                "v1:F6E462233C1E6C289BAFCD9E50163F27A5550AE338B2C0F7F9A17E63E3255F32"];
            yield return [new SeekPlayBackOperation(_entryId, double.Epsilon),
                "v1:BF6AE039FD4A2FEBD17DB85D859C58A85ECAE4CB8E79CE66CE74AB6476113AEC"];
            yield return [new SeekPlayBackOperation(_entryId, double.MaxValue),
                "v1:05D5B44815F3B5A6D21687FAA5CA4BB73159C9412712C5F4AEFB9F4E16C5925E"];
        }

        [Theory]
        [MemberData(nameof(KnownOperations))]
        public void CanonicalEncoding_MatchesFixedSha256Vectors(PlayBackOperation operation, string expected)
        {
            var command = Command(operation);

            Assert.Equal(_commandId, command.Metadata.CommandId);
            Assert.Equal(7, command.Metadata.ExpectedVersion);
            Assert.Equal(_deviceId, command.Metadata.DeviceId);
            Assert.Equal(expected, PlayBackCommandFingerPrint.Create(command));
        }

        [Fact]
        public void CommandIdentityVersionAndDevice_ArePartOfTheFingerprint()
        {
            var command = Command(new ClearPlayBackOperation());
            var fingerprint = PlayBackCommandFingerPrint.Create(command);

            Assert.NotEqual(
                fingerprint,
                PlayBackCommandFingerPrint.Create(command with
                {
                    Metadata = command.Metadata with { CommandId = _otherId }
                }));
            Assert.NotEqual(
                fingerprint,
                PlayBackCommandFingerPrint.Create(command with
                {
                    Metadata = command.Metadata with { DeviceId = _otherId }
                }));
            Assert.NotEqual(
                fingerprint,
                PlayBackCommandFingerPrint.Create(command with
                {
                    Metadata = command.Metadata with { ExpectedVersion = 8 }
                }));
        }

        [Fact]
        public void OrderedSelections_PreserveOrderAndDuplicateOccurrences()
        {
            var command = Command(new StartPlayBackOperation(
                new SelectionPlayBackContext([_entryId, _otherId, _entryId]), new BeginningPlayBackStart(), Shuffle: false));
            var fingerprint = PlayBackCommandFingerPrint.Create(command);
            var reordered = new StartPlayBackOperation(
                new SelectionPlayBackContext([_entryId, _entryId, _otherId]), new BeginningPlayBackStart(), Shuffle: false);
            var deduplicated = new StartPlayBackOperation(
                new SelectionPlayBackContext([_entryId, _otherId]), new BeginningPlayBackStart(), Shuffle: false);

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
        public void MultiSettingFingerprint_IncludesChangesAfterTheFirst()
        {
            var enabled = Command(new SettingsPlayBackOperation([
                new RepeatPlayBackSetting(PlayBackRepeatMode.Track),
                new ShufflePlayBackSetting(Shuffle: true)]));
            var disabled = enabled with
            {
                Operation = new SettingsPlayBackOperation([
                    new RepeatPlayBackSetting(PlayBackRepeatMode.Track),
                    new ShufflePlayBackSetting(Shuffle: false)])
            };

            Assert.NotEqual(
                PlayBackCommandFingerPrint.Create(enabled),
                PlayBackCommandFingerPrint.Create(disabled));
        }

        [Fact]
        public void MultiSettingFingerprint_RejectsUnsupportedLaterSetting()
        {
            var command = Command(new SettingsPlayBackOperation([
                new ShufflePlayBackSetting(Shuffle: true),
                new RepeatPlayBackSetting((PlayBackRepeatMode)99)]));

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlayBackCommandFingerPrint.Create(command));
        }

        [Fact]
        public void Encoding_IsIndependentOfTheCurrentCulture()
        {
            var command = Command(new SeekPlayBackOperation(_entryId, 1234.5678));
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
            var zero = Command(new SeekPlayBackOperation(_entryId, 0));
            var negativeZero = Command(new SeekPlayBackOperation(_entryId, BitConverter.Int64BitsToDouble(long.MinValue)));
            Assert.Equal(PlayBackCommandFingerPrint.Create(zero), PlayBackCommandFingerPrint.Create(negativeZero));

            var position = Command(new SeekPlayBackOperation(_entryId, 42.25));
            var nextPosition = Command(new SeekPlayBackOperation(_entryId, Math.BitIncrement(42.25)));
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
                PlayBackCommandFingerPrint.Create(Command(new SeekPlayBackOperation(_entryId, position))));
        }

        [Fact]
        public void UnsupportedEnumValues_AreRejectedInsteadOfBeingEncodedAsNumbers()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayBackCommandFingerPrint.Create(Command(
                new InsertPlayBackOperation(new FavoritesPlayBackContext(), (QueuePlacement)99))));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayBackCommandFingerPrint.Create(Command(
                new StartPlayBackOperation(new LibraryPlayBackContext((PlayBackLibrarySort)99), new BeginningPlayBackStart(), Shuffle: false))));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayBackCommandFingerPrint.Create(Command(
                new SettingsPlayBackOperation([new RepeatPlayBackSetting((PlayBackRepeatMode)99)]))));
        }
    }
}
