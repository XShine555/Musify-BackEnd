using Musify.Application.PlayBack.Models;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    /// <summary>Keeps the upcoming entries grouped by section: manual, then context, then autoplay.</summary>
    static class PlayBackQueueOrder
    {
        const int MaximumPlayedEntriesOutsideContext = 50;

        public static int CountUpcoming(PlayBackState state) =>
            state.Items.Count - state.FindEntryIndex(state.CurrentEntryId) - 1;

        public static List<QueueEntry> GetUpcomingManualEntries(PlayBackState state) =>
            state.Items
                .Skip(state.FindEntryIndex(state.CurrentEntryId) + 1)
                .Where(entry => entry.Section == PlayBackQueueSection.Manual)
                .ToList();

        public static void RemoveUpcomingManualEntries(PlayBackState state)
        {
            var currentIndex = state.FindEntryIndex(state.CurrentEntryId);

            state.Items = state.Items
                .Where((entry, index) => index <= currentIndex || entry.Section != PlayBackQueueSection.Manual)
                .ToList();
        }

        public static void GroupUpcomingBySection(PlayBackState state)
        {
            var firstUpcomingIndex = state.FindEntryIndex(state.CurrentEntryId) + 1;
            var upcomingEntries = state.Items
                .Skip(firstUpcomingIndex)
                .OrderBy(entry => GetRank(entry.Section))
                .ToList();

            state.Items.RemoveRange(firstUpcomingIndex, upcomingEntries.Count);
            state.Items.AddRange(upcomingEntries);
        }

        public static void MoveBefore(PlayBackState state, QueueEntry entry, Guid beforeEntryId)
        {
            state.Items.Remove(entry);

            var firstUpcomingIndex = state.FindEntryIndex(state.CurrentEntryId) + 1;
            var destinationIndex = state.FindEntryIndex(beforeEntryId);
            var destination = state.Items[destinationIndex];
            var previousRank = destinationIndex > firstUpcomingIndex
                ? GetRank(state.Items[destinationIndex - 1].Section)
                : 0;
            var entryRank = GetRank(entry.Section);
            var keepsSection = previousRank <= entryRank && entryRank <= GetRank(destination.Section);

            if (keepsSection)
            {
                state.Items.Insert(destinationIndex, entry);
                return;
            }

            if (destination.Section == PlayBackQueueSection.Context)
            {
                ReserveOriginalOrder(state, destination.OriginalOrder);
                state.Items.Insert(destinationIndex, entry with
                {
                    Section = destination.Section,
                    OriginalOrder = destination.OriginalOrder
                });
                return;
            }

            state.Items.Insert(destinationIndex, entry with { Section = destination.Section });
        }

        public static void ShuffleContext(PlayBackState state)
        {
            var remainingEntries = TakeRemainingContextEntries(state).ToArray();

            Random.Shared.Shuffle(remainingEntries);
            state.Items.AddRange(remainingEntries);
            GroupUpcomingBySection(state);
        }

        public static void RestoreContextOrder(PlayBackState state)
        {
            var lastContextOrder = FindLastContextOrder(state);
            var remainingEntries = TakeRemainingContextEntries(state)
                .OrderBy(entry => entry.OriginalOrder)
                .ToList();
            var skippedEntries = remainingEntries.Where(entry => entry.OriginalOrder <= lastContextOrder);
            var followingEntries = remainingEntries.Where(entry => entry.OriginalOrder > lastContextOrder);

            state.Items.InsertRange(0, skippedEntries);
            state.Items.AddRange(followingEntries);
            GroupUpcomingBySection(state);
        }

        public static void TrimHistory(PlayBackState state)
        {
            var currentIndex = state.FindEntryIndex(state.CurrentEntryId);
            var expiredIds = state.Items
                .Take(Math.Max(0, currentIndex))
                .Where(entry => entry.Section != PlayBackQueueSection.Context)
                .SkipLast(MaximumPlayedEntriesOutsideContext)
                .Select(entry => entry.Id)
                .ToHashSet();

            if (expiredIds.Count > 0)
                state.Items.RemoveAll(entry => expiredIds.Contains(entry.Id));
        }

        static List<QueueEntry> TakeRemainingContextEntries(PlayBackState state)
        {
            var currentIndex = state.FindEntryIndex(state.CurrentEntryId);
            var remainingEntries = state.Items
                .Where((entry, index) => entry.Section == PlayBackQueueSection.Context
                    && index != currentIndex
                    && (index > currentIndex || !entry.IsPlayed))
                .ToList();
            var remainingIds = remainingEntries.Select(entry => entry.Id).ToHashSet();

            state.Items.RemoveAll(entry => remainingIds.Contains(entry.Id));

            return remainingEntries;
        }

        static long FindLastContextOrder(PlayBackState state)
        {
            var currentIndex = state.FindEntryIndex(state.CurrentEntryId);

            for (var index = currentIndex; index >= 0; index--)
            {
                var entry = state.Items[index];

                if (entry.Section == PlayBackQueueSection.Context && (index == currentIndex || entry.IsPlayed))
                    return entry.OriginalOrder;
            }

            return long.MinValue;
        }

        static void ReserveOriginalOrder(PlayBackState state, long originalOrder)
        {
            for (var index = 0; index < state.Items.Count; index++)
            {
                var entry = state.Items[index];

                if (entry.Section == PlayBackQueueSection.Context && entry.OriginalOrder >= originalOrder)
                    state.Items[index] = entry with { OriginalOrder = entry.OriginalOrder + 1 };
            }
        }

        static int GetRank(PlayBackQueueSection section) => section switch
        {
            PlayBackQueueSection.Manual => 1,
            PlayBackQueueSection.Context => 2,
            PlayBackQueueSection.Autoplay => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(section), "Unsupported queue section.")
        };
    }
}
