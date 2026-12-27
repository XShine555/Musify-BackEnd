using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack.Extensions;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackCommandExecutor(
        IDatabase database,
        PlayBackContextResolver resolver,
        PlayBackQueue queue,
        IEventBus eventBus,
        PlayBackStateStore stateStore,
        PlayBackDeviceStore deviceStore,
        PlayBackAutoplayRefiller autoplayRefiller,
        TimeProvider timeProvider)
    {
        public async Task<PlayBackOperationResult> ExecuteAsync(
            long userId,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            var receiptId = $"{userId}:{command.Metadata.CommandId}";
            var fingerprint = PlayBackCommandFingerprint.Create(command);

            var previousResult = await FindPreviousResultAsync(receiptId, fingerprint, cancellationToken);
            if (previousResult.HasValue)
                return previousResult.Value;

            var session = await database.PlayBackSessions
                .SingleOrDefaultAsync(session => session.UserId == userId, cancellationToken);

            var currentVersion = session?.Version ?? 0;
            if (currentVersion != command.Metadata.ExpectedVersion)
            {
                return await ResolveConflictAsync(
                    receiptId,
                    fingerprint,
                    "Queue version changed. Reload before issuing another command.",
                    cancellationToken);
            }

            var result = ChangesOnlyProgress(command.Operation)
                ? await ExecuteProgressCommandAsync(userId, session, command, cancellationToken)
                : await ExecuteQueueCommandAsync(userId, session, command, cancellationToken);

            if (result is not Success)
                return result;

            return await SaveCommandAsync(receiptId, fingerprint, cancellationToken);
        }

        static bool ChangesOnlyProgress(PlayBackOperation operation) =>
            operation is CheckpointPlayBackOperation || operation is SeekPlayBackOperation
            || operation is SetPlayingPlayBackOperation;

        async Task<PlayBackOperationResult> ExecuteQueueCommandAsync(
            long userId,
            PlayBackSession? session,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            var operation = command.Operation;

            var queueEntries = await database.PlayBackQueueEntries
                .Where(entry => entry.UserId == userId)
                .OrderBy(entry => entry.Position)
                .ToListAsync(cancellationToken);

            var selectionTrackIds = await stateStore.LoadSelectionTrackIdsAsync(session, cancellationToken);
            var state = stateStore.ReadState(session, queueEntries, selectionTrackIds);

            var resolution = await ResolveEntriesAsync(userId, operation, cancellationToken);
            if (resolution is not List<QueueEntry> resolvedEntries)
                return resolution switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    _ => throw new UnreachableException("The success case is handled above."),
                };

            if (session == null && operation is InsertPlayBackOperation)
                state.ActiveDeviceId = command.Metadata.DeviceId;

            var targetValidation = await ValidateTransferTargetAsync(userId, operation, cancellationToken);
            if (targetValidation is not Success)
                return targetValidation;

            var isActiveDeviceOnline = await IsRemoteActiveDeviceOnlineAsync(
                userId, state, command, cancellationToken);

            if (operation is NextPlayBackOperation || operation is EndedPlayBackOperation)
            {
                await RemoveUnavailableEntriesAsync(state, cancellationToken);
                await autoplayRefiller.RefillAsync(userId, state, startsNewContext: false, cancellationToken);
            }

            var applicationResult = await ApplyOperationAsync(
                state, command, resolvedEntries, isActiveDeviceOnline, cancellationToken);
            if (applicationResult is not Success)
                return applicationResult;

            if (ShortensUpcomingEntries(operation))
            {
                await autoplayRefiller.RefillAsync(
                    userId,
                    state,
                    startsNewContext: operation is StartPlayBackOperation,
                    cancellationToken);
            }

            await UpdateStoredStateAsync(userId, session, queueEntries, state, operation, cancellationToken);

            return new Success();
        }

        async Task<PlayBackEntriesResult> ResolveEntriesAsync(
            long userId,
            PlayBackOperation operation,
            CancellationToken cancellationToken)
        {
            return operation switch
            {
                StartPlayBackOperation start => await resolver.ResolveAsync(userId, start.Context, cancellationToken),
                InsertPlayBackOperation insert => await resolver.ResolveAsync(userId, insert.Context, cancellationToken),
                _ => new List<QueueEntry>()
            };
        }

        async Task UpdateStoredStateAsync(
            long userId,
            PlayBackSession? session,
            List<PlayBackQueueEntry> queueEntries,
            PlayBackState state,
            PlayBackOperation operation,
            CancellationToken cancellationToken)
        {
            var previousActiveDeviceId = session?.ActiveDeviceId;
            session ??= stateStore.CreateSession(userId);

            stateStore.UpdateSession(session, state);
            if (operation is StartPlayBackOperation)
                await stateStore.UpdateContextAsync(session, state.Context, cancellationToken);

            stateStore.SynchronizeQueueEntries(userId, queueEntries, state.Items);

            await eventBus.PublishAsync(
                new PlayBackTrackChangedEvent(userId, session.Version),
                cancellationToken);

            if (state.ActiveDeviceId != previousActiveDeviceId)
                await eventBus.PublishAsync(new PlayBackDevicesChangedEvent(userId), cancellationToken);
        }

        static bool ShortensUpcomingEntries(PlayBackOperation operation) =>
            operation is StartPlayBackOperation || operation is SelectPlayBackOperation
            || operation is RemovePlayBackOperation || operation is ClearPlayBackOperation
            || operation is SettingsPlayBackOperation;

        async Task<PlayBackOperationResult> ValidateTransferTargetAsync(
            long userId,
            PlayBackOperation operation,
            CancellationToken cancellationToken)
        {
            if (operation is not TransferPlayBackOperation transfer)
                return new Success();

            if (await deviceStore.IsOnlineAsync(userId, transfer.TargetDeviceId, cancellationToken))
                return new Success();

            return new Conflict("The target device is not available.");
        }

        async Task<bool> IsRemoteActiveDeviceOnlineAsync(
            long userId,
            PlayBackState state,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            var choosesTrack = command.Operation is StartPlayBackOperation || command.Operation is SelectPlayBackOperation;
            if (!choosesTrack
                || state.ActiveDeviceId == null
                || state.ActiveDeviceId == command.Metadata.DeviceId)
            {
                return false;
            }

            return await deviceStore.IsOnlineAsync(userId, state.ActiveDeviceId.Value, cancellationToken);
        }

        async Task<PlayBackOperationResult> ExecuteProgressCommandAsync(
            long userId,
            PlayBackSession? session,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            if (session == null)
                return new Conflict("The PlayBack session has no current entry.");

            var currentEntry = await database.PlayBackQueueEntries
                .SingleOrDefaultAsync(entry => entry.UserId == userId
                    && entry.Id == session.CurrentEntryId,
                    cancellationToken);

            var state = stateStore.ReadProgressState(session, currentEntry);
            var operationResult = await ApplyOperationAsync(
                state, command, Array.Empty<QueueEntry>(), isActiveDeviceOnline: false, cancellationToken);

            if (operationResult is not Success)
                return operationResult;

            var notifyClients = command.Operation is not CheckpointPlayBackOperation
                || session.IsPlaying != state.IsPlaying;
            stateStore.UpdateSession(session, state);
            if (notifyClients)
            {
                await eventBus.PublishAsync(
                    new PlayBackTrackChangedEvent(userId, session.Version),
                    cancellationToken);
            }

            return new Success();
        }

        async Task<PlayBackOperationResult> ApplyOperationAsync(
            PlayBackState state,
            PlayBackCommand command,
            IReadOnlyList<QueueEntry> resolvedEntries,
            bool isActiveDeviceOnline,
            CancellationToken cancellationToken)
        {
            var result = queue.Apply(
                state, command, resolvedEntries, timeProvider.GetUtcNow().UtcDateTime, isActiveDeviceOnline);
            if (result is not Success)
                return result;

            return await ValidateCurrentTrackAsync(state, cancellationToken);
        }

        async Task RemoveUnavailableEntriesAsync(PlayBackState state, CancellationToken cancellationToken)
        {
            if (state.Items.Count == 0)
                return;

            var trackIds = state.Items.Select(item => item.TrackId).Distinct().ToArray();
            var availableTrackIds = await database.Tracks
                .AsNoTracking()
                .WherePlayable()
                .Where(track => trackIds.Contains(track.Id))
                .Select(track => track.Id)
                .ToListAsync(cancellationToken);

            var availableTracks = availableTrackIds.ToHashSet();

            state.Items.RemoveAll(item =>
                item.Id != state.CurrentEntryId && !availableTracks.Contains(item.TrackId));
        }

        async Task<PlayBackOperationResult> ValidateCurrentTrackAsync(
            PlayBackState state,
            CancellationToken cancellationToken)
        {
            if (!state.CurrentEntryId.HasValue)
                return new Success();

            var currentTrackId = state.Items.Single(item => item.Id == state.CurrentEntryId).TrackId;
            var playableTrack = await database.Tracks
                .AsNoTracking()
                .WherePlayable()
                .Where(track => track.Id == currentTrackId)
                .Select(track => new { track.DurationSeconds })
                .SingleOrDefaultAsync(cancellationToken);

            if (playableTrack == null)
            {
                if (state.IsPlaying)
                {
                    return new Conflict("Current track is no longer available. Select another entry.");
                }

                state.PositionSeconds = 0;
                return new Success();
            }

            var maximumPosition = Math.Max(0, playableTrack.DurationSeconds);
            state.PositionSeconds = Math.Clamp(state.PositionSeconds, 0, maximumPosition);
            return new Success();
        }

        async Task<PlayBackOperationResult> SaveCommandAsync(
            string receiptId,
            string fingerprint,
            CancellationToken cancellationToken)
        {
            database.PlayBackCommandReceipts.Add(new PlayBackCommandReceipt
            {
                Id = receiptId,
                FingerPrint = fingerprint
            });

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return await ResolveConflictAsync(
                    receiptId, fingerprint, "Queue changed concurrently. Reload the queue.", cancellationToken);
            }
            catch (DbUpdateException exception) when (database.IsUniqueConstraintViolation(exception))
            {
                return await ResolveConflictAsync(
                    receiptId, fingerprint, "Queue changed concurrently. Reload the queue.", cancellationToken);
            }

            return new Success();
        }

        // Null when the command has not been executed before.
        async Task<PlayBackOperationResult?> FindPreviousResultAsync(
            string receiptId,
            string fingerprint,
            CancellationToken cancellationToken)
        {
            var receipt = await database.PlayBackCommandReceipts
                .AsNoTracking()
                .SingleOrDefaultAsync(receipt => receipt.Id == receiptId, cancellationToken);

            if (receipt == null)
                return null;

            if (receipt.FingerPrint != fingerprint)
                return new Conflict("Command ID was already used for a different command.");

            return new Success();
        }

        async Task<PlayBackOperationResult> ResolveConflictAsync(
            string receiptId,
            string fingerprint,
            string description,
            CancellationToken cancellationToken)
        {
            var previousResult = await FindPreviousResultAsync(receiptId, fingerprint, cancellationToken);

            return previousResult ?? new Conflict(description);
        }
    }
}
