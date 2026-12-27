using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackQueueSectionTests
    {
        readonly PlayBackQueue _queue = new PlayBackQueue(TestConfigurations.PlayBack());

        readonly Guid _deviceId = Guid.NewGuid();

        readonly PlayBackState _state = new PlayBackState();

        readonly Dictionary<Guid, string> _names = [];

        QueueEntry Entry(string name, int order, PlayBackQueueSection section = PlayBackQueueSection.Context)
        {
            var entry = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, order, PlayBackEntryOrigin.Selection)
            {
                Section = section
            };
            _names[entry.Id] = name;

            return entry;
        }

        PlayBackOperationResult Apply(PlayBackOperation operation, params QueueEntry[] resolved) =>
            _queue.Apply(_state, new PlayBackCommand(Guid.NewGuid(), 0, _deviceId, operation), resolved, TestClock.Now, isActiveDeviceOnline: false);

        void Start(string names, string selectedName, bool shuffle = false)
        {
            var entries = names.Split(' ').Select((name, index) => Entry(name, index)).ToArray();
            var selected = entries.Single(entry => _names[entry.Id] == selectedName);

            Apply(
                new StartPlayBackOperation(new FavoritesPlayBackContext(), new TrackPlayBackStart(selected.TrackId), shuffle),
                entries).AssertSuccess();
        }

        void Insert(string name, QueuePlacement placement)
        {
            var entry = Entry(name, 0);

            Apply(new InsertPlayBackOperation(new TrackPlayBackContext(entry.TrackId), placement), entry).AssertSuccess();
        }

        void AddAutoplay(params string[] names) =>
            _state.Items.AddRange(names.Select(name => Entry(name, 1000, PlayBackQueueSection.Autoplay)));

        void Next() => Apply(new NextPlayBackOperation(_state.CurrentEntryId.GetValueOrDefault())).AssertSuccess();

        void SetShuffle(bool isShuffling) =>
            Apply(new SettingsPlayBackOperation([new ShufflePlayBackSetting(isShuffling)])).AssertSuccess();

        Guid Id(string name) => _names.Single(pair => pair.Value == name).Key;

        string Current => _names[_state.CurrentEntryId.GetValueOrDefault()];

        IEnumerable<QueueEntry> UpcomingEntries => _state.Items.Skip(_state.FindEntryIndex(_state.CurrentEntryId) + 1);

        string Upcoming => string.Join(' ', UpcomingEntries.Select(entry => _names[entry.Id]));

        string InSection(PlayBackQueueSection section) =>
            string.Join(' ', UpcomingEntries.Where(entry => entry.Section == section).Select(entry => _names[entry.Id]));

        [Fact]
        public void AddToQueue_PlaysBeforeTheContext_InTheOrderAdded()
        {
            Start("c1 c2 c3", "c1");

            Insert("m1", QueuePlacement.End);
            Insert("m2", QueuePlacement.End);
            Insert("m0", QueuePlacement.Next);

            Assert.Equal("m0 m1 m2 c2 c3", Upcoming);
            Assert.Equal("m0 m1 m2", InSection(PlayBackQueueSection.Manual));
        }

        [Fact]
        public void Start_ReplacesContextAndAutoplay_ButKeepsPendingManualEntries()
        {
            Start("c1 c2 c3", "c1");
            Insert("m1", QueuePlacement.End);
            AddAutoplay("a1");

            Start("d1 d2 d3", "d2");

            Assert.Equal("d2", Current);
            Assert.Equal("m1 d3", Upcoming);
        }

        [Fact]
        public void Start_WithShuffle_IncludesTracksBeforeTheSelectedOne()
        {
            Start("c1 c2 c3 c4 c5", "c4", shuffle: true);

            Assert.Equal("c4", Current);
            Assert.Equal(["c1", "c2", "c3", "c5"], Upcoming.Split(' ').Order());
        }

        [Fact]
        public void Shuffle_AffectsOnlyUnplayedContextEntries()
        {
            Start("c1 c2 c3 c4 c5", "c2");
            Next();
            Insert("m1", QueuePlacement.End);
            AddAutoplay("a1", "a2");

            SetShuffle(isShuffling: true);

            Assert.Equal("m1", InSection(PlayBackQueueSection.Manual));
            Assert.Equal(["c1", "c4", "c5"], InSection(PlayBackQueueSection.Context).Split(' ').Order());
            Assert.Equal("a1 a2", InSection(PlayBackQueueSection.Autoplay));
        }

        [Fact]
        public void DisablingShuffle_ContinuesAfterTheCurrentContextEntry()
        {
            Start("c1 c2 c3 c4 c5", "c3", shuffle: true);
            AddAutoplay("a1");

            SetShuffle(isShuffling: false);

            Assert.Equal("c3", Current);
            Assert.Equal("c4 c5 a1", Upcoming);
        }

        [Fact]
        public void DisablingShuffle_WhileAManualEntryPlays_ContinuesAfterTheLastContextEntry()
        {
            Start("c1 c2 c3 c4", "c2", shuffle: true);
            Insert("m1", QueuePlacement.End);
            Next();

            SetShuffle(isShuffling: false);

            Assert.Equal("m1", Current);
            Assert.Equal("c3 c4", Upcoming);
        }

        [Fact]
        public void Clear_RemovesOnlyManualEntries()
        {
            Start("c1 c2", "c1");
            Insert("m1", QueuePlacement.End);
            AddAutoplay("a1");

            Apply(new ClearPlayBackOperation()).AssertSuccess();

            Assert.Equal("c2 a1", Upcoming);
        }

        [Fact]
        public void SelectingAContextEntry_KeepsManualEntriesNext()
        {
            Start("c1 c2 c3 c4", "c1");
            Insert("m1", QueuePlacement.End);

            Apply(new SelectPlayBackOperation(Id("c3"))).AssertSuccess();

            Assert.Equal("c3", Current);
            Assert.Equal("m1 c4", Upcoming);
        }

        [Fact]
        public void SelectingAManualEntry_SkipsTheManualEntriesBeforeIt()
        {
            Start("c1 c2", "c1");
            Insert("m1", QueuePlacement.End);
            Insert("m2", QueuePlacement.End);
            Insert("m3", QueuePlacement.End);

            Apply(new SelectPlayBackOperation(Id("m2"))).AssertSuccess();

            Assert.Equal("m3 c2", Upcoming);
        }

        [Fact]
        public void Previous_KeepsSectionsGrouped()
        {
            Start("c1 c2 c3", "c1");
            Next();
            Insert("m1", QueuePlacement.End);

            Apply(new PreviousPlayBackOperation()).AssertSuccess();

            Assert.Equal("c1", Current);
            Assert.Equal("m1 c2 c3", Upcoming);
        }

        [Theory]
        [InlineData("c3", "m1", "c3 m1 m2 c2 a1 a2", PlayBackQueueSection.Manual)]
        [InlineData("a2", "c3", "m1 m2 c2 a2 c3 a1", PlayBackQueueSection.Context)]
        [InlineData("m1", "c3", "m2 c2 m1 c3 a1 a2", PlayBackQueueSection.Context)]
        [InlineData("m1", "c2", "m2 m1 c2 c3 a1 a2", PlayBackQueueSection.Manual)]
        [InlineData("c2", "a1", "m1 m2 c3 c2 a1 a2", PlayBackQueueSection.Context)]
        [InlineData("c3", "c2", "m1 m2 c3 c2 a1 a2", PlayBackQueueSection.Context)]
        [InlineData("m2", "a2", "m1 c2 c3 a1 m2 a2", PlayBackQueueSection.Autoplay)]
        public void Move_AdoptsTheDestinationSection_OnlyWhenItsOwnNoLongerFits(
            string moved,
            string before,
            string expected,
            PlayBackQueueSection expectedSection)
        {
            Start("c1 c2 c3", "c1");
            Insert("m1", QueuePlacement.End);
            Insert("m2", QueuePlacement.End);
            AddAutoplay("a1", "a2");

            Apply(new MovePlayBackOperation(Id(moved), Id(before))).AssertSuccess();

            Assert.Equal(expected, Upcoming);
            Assert.Equal(expectedSection, _state.Items.Single(entry => entry.Id == Id(moved)).Section);
        }

        [Fact]
        public void EntryMovedIntoTheContext_KeepsItsPlaceWhenShuffleIsDisabled()
        {
            Start("c1 c2 c3 c4", "c1");
            AddAutoplay("a1");
            Apply(new MovePlayBackOperation(Id("a1"), Id("c3"))).AssertSuccess();

            SetShuffle(isShuffling: true);
            SetShuffle(isShuffling: false);

            Assert.Equal("c2 a1 c3 c4", Upcoming);
        }

        [Theory]
        [InlineData("m1", "m2 m1 c2 c3 a1")]
        [InlineData("c2", "m1 m2 c3 c2 a1")]
        public void MoveToEnd_StaysInItsOwnSection(string moved, string expected)
        {
            Start("c1 c2 c3", "c1");
            Insert("m1", QueuePlacement.End);
            Insert("m2", QueuePlacement.End);
            AddAutoplay("a1");

            Apply(new MoveToEndPlayBackOperation(Id(moved))).AssertSuccess();

            Assert.Equal(expected, Upcoming);
        }

        [Fact]
        public void DisablingAutoplay_RemovesItsUpcomingEntries()
        {
            Start("c1 c2", "c1");
            AddAutoplay("a1", "a2");

            Apply(new SettingsPlayBackOperation([new AutoplayPlayBackSetting(Autoplay: false)])).AssertSuccess();

            Assert.False(_state.IsAutoplayEnabled);
            Assert.Equal("c2", Upcoming);
        }

        [Fact]
        public void History_KeepsTheContext_AndTheLatestFiftyOtherEntries()
        {
            Start("c1 c2", "c1");
            Next();
            AddAutoplay(Enumerable.Range(0, 80).Select(index => $"a{index}").ToArray());

            for (var index = 0; index < 80; index++)
            {
                Next();
            }

            Assert.Equal("a79", Current);
            Assert.Equal(2, _state.Items.Count(entry => entry.Section == PlayBackQueueSection.Context));
            Assert.Equal(51, _state.Items.Count(entry => entry.Section == PlayBackQueueSection.Autoplay));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void AnySequenceOfOperations_KeepsSectionsGroupedAndEntriesUnique(int seed)
        {
            var random = new Random(seed);
            Start("c1 c2 c3 c4 c5 c6 c7 c8", "c3");

            for (var step = 0; step < 400; step++)
            {
                RunRandomOperation(random, step);

                var ranks = UpcomingEntries.Select(entry => Array.IndexOf(
                    [PlayBackQueueSection.Manual, PlayBackQueueSection.Context, PlayBackQueueSection.Autoplay],
                    entry.Section)).ToArray();
                Assert.Equal(ranks.Order(), ranks);
                Assert.Equal(_state.Items.Count, _state.Items.DistinctBy(entry => entry.Id).Count());
                Assert.Contains(_state.Items, entry => entry.Id == _state.CurrentEntryId);
            }
        }

        void RunRandomOperation(Random random, int step)
        {
            var upcoming = UpcomingEntries.ToArray();

            switch (random.Next(9))
            {
                case 0:
                    Insert($"m{step}", QueuePlacement.Next);
                    break;
                case 1:
                    Insert($"m{step}", QueuePlacement.End);
                    break;
                case 2:
                    Next();
                    break;
                case 3:
                    Apply(new PreviousPlayBackOperation()).AssertSuccess();
                    break;
                case 4:
                    Apply(new SelectPlayBackOperation(_state.Items[random.Next(_state.Items.Count)].Id)).AssertSuccess();
                    break;
                case 5:
                    SetShuffle(!_state.Shuffle);
                    break;
                case 6:
                    AddAutoplay($"a{step}");
                    break;
                case 7 when upcoming.Length > 1:
                    Apply(new MovePlayBackOperation(
                        upcoming[random.Next(upcoming.Length)].Id,
                        upcoming[random.Next(upcoming.Length)].Id)).AssertSuccess();
                    break;
                case 8 when upcoming.Length > 0:
                    Apply(new MoveToEndPlayBackOperation(upcoming[random.Next(upcoming.Length)].Id)).AssertSuccess();
                    break;
            }
        }
    }
}
