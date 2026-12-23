using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack.Extensions;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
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
            var operation = command.Operation;
            var receiptId = $"{userId}:{command.Metadata.CommandId}";
            var fingerPrint = PlayBackCommandFingerPrint.Create(command);
            var replay = await CheckReceiptAsync(receiptId, fingerPrint, cancellationToken);

            if (replay is Conflict conflict)
                return conflict;

            if (replay is bool isReplay && isReplay)
                return new Success();

            var session = await database.PlayBackSessions
                .SingleOrDefaultAsync(session => session.UserId == userId, cancellationToken);

            var currentVersion = session?.Version ?? 0;
            if (currentVersion != command.Metadata.ExpectedVersion)
            {
                return await ResolveConflictAsync(
                    receiptId,
                    fingerPrint,
                    "Queue version changed. Reload before issuing another command.",
                    cancellationToken);
            }

            var isProgressOnly = operation.Type == PlayBackCommandType.Checkpoint
                || operation.Type == PlayBackCommandType.Seek
                || operation.Type == PlayBackCommandType.SetPlaying;

            if (isProgressOnly)
            {
                return await ExecuteProgressCommandAsync(
                    userId,
                    session,
                    command,
                    receiptId,
                    fingerPrint,
                    cancellationToken);
            }

            var queueEntries = await database.PlayBackQueueEntries
                .Where(entry => entry.UserId == userId)
                .OrderBy(entry => entry.Position)
                .ToListAsync(cancellationToken);

            var selectionTrackIds = await stateStore.LoadSelectionTrackIdsAsync(session, cancellationToken);
            var state = stateStore.ReadState(session, queueEntries, selectionTrackIds);

            IReadOnlyList<QueueEntry> resolvedEntries = Array.Empty<QueueEntry>();
            if (operation.Type == PlayBackCommandType.Start || operation.Type == PlayBackCommandType.Insert)
            {
                var context = operation.Type == PlayBackCommandType.Start
                    ? ((StartPlayBackOperation)operation).Context
                    : ((InsertPlayBackOperation)operation).Context;

                var resolution = await resolver.ResolveAsync(userId, context, cancellationToken);
                if (resolution is not List<QueueEntry> entries)
                    return resolution switch
                    {
                        NotFound error => error,
                        ValidationFailed error => error,
                        _ => throw new UnreachableException("The success case is handled above."),
                    };

                resolvedEntries = entries;
            }

            var previousActiveDeviceId = state.ActiveDeviceId;

            if (session == null && operation.Type == PlayBackCommandType.Insert)
            {
                state.ActiveDeviceId = command.Metadata.DeviceId;
            }

            var targetValidation = await ValidateTransferTargetAsync(userId, operation, cancellationToken);
            if (targetValidation is not Success)
                return targetValidation;

            var isActiveDeviceOnline = await IsRemoteActiveDeviceOnlineAsync(
                userId, state, command, cancellationToken);

            if (operation.Type == PlayBackCommandType.Next || operation.Type == PlayBackCommandType.Ended)
            {
                await RemoveUnavailableEntriesAsync(state, cancellationToken);
                await autoplayRefiller.RefillAsync(userId, state, startsNewContext: false, cancellationToken);
            }

            var applicationResult = await ApplyOperationAsync(
                state, command, resolvedEntries, isActiveDeviceOnline, cancellationToken);

            if (applicationResult is not Success)
                return applicationResult;

            if (ShortensUpcomingEntries(operation.Type))
            {
                await autoplayRefiller.RefillAsync(
                    userId,
                    state,
                    startsNewContext: operation.Type == PlayBackCommandType.Start,
                    cancellationToken);
            }

            session ??= stateStore.CreateSession(userId);

            stateStore.UpdateSession(session, state);
            if (operation.Type == PlayBackCommandType.Start)
            {
                await stateStore.UpdateContextAsync(session, state.Context, cancellationToken);
            }

            stateStore.SynchronizeQueueEntries(userId, queueEntries, state.Items);

            await eventBus.PublishAsync(
                new PlayBackTrackChangedEvent(userId, session.Version),
                cancellationToken);

            if (state.ActiveDeviceId != previousActiveDeviceId)
            {
                await eventBus.PublishAsync(new PlayBackDevicesChangedEvent(userId), cancellationToken);
            }

            return await SaveCommandAsync(receiptId, fingerPrint, cancellationToken);
        }

        static bool ShortensUpcomingEntries(PlayBackCommandType type) =>
            type == PlayBackCommandType.Start || type == PlayBackCommandType.Select
            || type == PlayBackCommandType.Remove || type == PlayBackCommandType.Clear
            || type == PlayBackCommandType.Settings;

        async Task<PlayBackOperationResult> ValidateTransferTargetAsync(
            long userId,
            PlayBackOperation operation,
            CancellationToken cancellationToken)
        {
            if (operation.Type != PlayBackCommandType.Transfer)
                return new Success();

            var targetDeviceId = ((TransferPlayBackOperation)operation).TargetDeviceId;
            if (await deviceStore.IsOnlineAsync(userId, targetDeviceId, cancellationToken))
                return new Success();

            return new Conflict("The target device is not available.");
        }

        async Task<bool> IsRemoteActiveDeviceOnlineAsync(
            long userId,
            PlayBackState state,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            if (command.Operation.Type != PlayBackCommandType.Start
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
            string receiptId,
            string fingerprint,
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

            var notifyClients = command.Operation.Type != PlayBackCommandType.Checkpoint
                || session.IsPlaying != state.IsPlaying;
            stateStore.UpdateSession(session, state);
            if (notifyClients)
            {
                await eventBus.PublishAsync(
                    new PlayBackTrackChangedEvent(userId, session.Version),
                    cancellationToken);
            }

            return await SaveCommandAsync(receiptId, fingerprint, cancellationToken);
        }

        async Task<PlayBackOperationResult> ApplyOperationAsync(
            PlayBackState state,
            PlayBackCommand command,
            IReadOnlyList<QueueEntry> resolvedEntries,
            bool isActiveDeviceOnline,
            CancellationToken cancellationToken)
        {
            var result = queue.Apply(
                state, command, resolvedEntries, timeProvider.GetUtcNow().UtcDateTime, isActiveDeviceOnline: isActiveDeviceOnline);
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

        async Task<PlayBackReceiptResult> CheckReceiptAsync(
            string receiptId,
            string fingerPrint,
            CancellationToken cancellationToken)
        {
            var receipt = await database.PlayBackCommandReceipts
                .AsNoTracking()
                .SingleOrDefaultAsync(receipt => receipt.Id == receiptId, cancellationToken);

            if (receipt == null)
                return false;

            if (receipt.FingerPrint != fingerPrint)
            {
                return new Conflict("Command ID was already used for a different command.");
            }

            return true;
        }

        async Task<PlayBackOperationResult> ResolveConflictAsync(
            string receiptId,
            string fingerprint,
            string description,
            CancellationToken cancellationToken)
        {
            var replay = await CheckReceiptAsync(receiptId, fingerprint, cancellationToken);

            if (replay is Conflict conflict)
                return conflict;

            if (replay is bool isReplay && isReplay)
                return new Success();

            return new Conflict(description);
        }
    }
}
