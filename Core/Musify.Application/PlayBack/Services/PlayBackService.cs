using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack.Extensions;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Responses;
using Musify.Domain.Entities.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackService(
        IDatabase database,
        PlayBackContextResolver resolver,
        PlayBackQueue queue,
        IEventBus eventBus,
        PlayBackStateStore stateStore,
        PlayBackSnapShotReader snapshotReader)
    {
        public async Task<ErrorOr<PlayBackSnapShot>> ExecuteAsync(
            long userId,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            var result = await ApplyCommandAsync(userId, command, cancellationToken);
            if (result.IsError)
                return result.Errors;

            return await snapshotReader.GetAsync(userId, cancellationToken);
        }

        public Task<ErrorOr<Success>> CheckpointAsync(
            long userId,
            PlayBackCommand command,
            CancellationToken cancellationToken) =>
            ApplyCommandAsync(userId, command, cancellationToken);

        async Task<ErrorOr<Success>> ApplyCommandAsync(
            long userId,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            var operation = command.Operation;
            var receiptId = $"{userId}:{command.CommandId}";
            var fingerPrint = PlayBackCommandFingerPrint.Create(command);
            var replay = await CheckReceiptAsync(receiptId, fingerPrint, cancellationToken);

            if (replay.IsError)
                return replay.Errors;

            if (replay.Value)
                return new Success();

            var session = await database.PlayBackSessions
                .SingleOrDefaultAsync(session => session.UserId == userId, cancellationToken);

            var currentVersion = session?.Version ?? 0;
            if (currentVersion != command.ExpectedVersion)
                return await ResolveConflictAsync(
                    receiptId, fingerPrint, "Queue version changed. Reload before issuing another command.", cancellationToken);

            var isProgressOnly = operation.Type == PlayBackCommandType.Checkpoint
                || operation.Type == PlayBackCommandType.Seek
                || operation.Type == PlayBackCommandType.SetPlaying;

            if (isProgressOnly)
                return await ExecuteProgressCommandAsync(
                    userId,
                    session,
                    command,
                    receiptId,
                    fingerPrint,
                    cancellationToken);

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
                if (resolution.IsError)
                    return resolution.Errors;

                resolvedEntries = resolution.Value;
            }

            if (session == null&& operation.Type == PlayBackCommandType.Insert)
                state.ActiveDeviceId = command.DeviceId;

            if (operation.Type == PlayBackCommandType.Next || operation.Type == PlayBackCommandType.Ended)
                await RemoveUnavailableEntriesAsync(state, cancellationToken);

            var applicationResult = queue.Apply(state, command, resolvedEntries, DateTime.UtcNow);

            if (applicationResult.IsError)
                return applicationResult.Errors;

            var trackValidation = await ValidateCurrentTrackAsync(state, cancellationToken);

            if (trackValidation.IsError)
                return trackValidation.Errors;

            session ??= stateStore.CreateSession(userId);

            stateStore.UpdateSession(session, state);
            if (operation.Type == PlayBackCommandType.Start)
                await stateStore.UpdateContextAsync(session, state.Context, cancellationToken);

            stateStore.SynchronizeQueueEntries(userId, queueEntries, state.Items);

            await eventBus.PublishAsync(new PlayBackTrackChangedEvent(userId, session.Version), cancellationToken);

            return await SaveCommandAsync(receiptId, fingerPrint, cancellationToken);
        }

        async Task<ErrorOr<Success>> ExecuteProgressCommandAsync(
            long userId,
            PlayBackSession? session,
            PlayBackCommand command,
            string receiptId,
            string fingerprint,
            CancellationToken cancellationToken)
        {
            if (session == null)
                return Error.Conflict(description: "The PlayBack session has no current entry.");

            var currentEntry = await database.PlayBackQueueEntries
                .SingleOrDefaultAsync(entry => entry.UserId == userId
                    && entry.Id == session.CurrentEntryId,
                    cancellationToken);

            var state = stateStore.ReadProgressState(session, currentEntry);
            var operationResult = queue.Apply(state, command, Array.Empty<QueueEntry>(), DateTime.UtcNow);

            if (operationResult.IsError)
                return operationResult.Errors;

            var trackValidation = await ValidateCurrentTrackAsync(state, cancellationToken);

            if (trackValidation.IsError)
                return trackValidation.Errors;

            var notifyClients = command.Operation.Type != PlayBackCommandType.Checkpoint
                || session.IsPlaying != state.IsPlaying;
            stateStore.UpdateSession(session, state);
            if (notifyClients)
                await eventBus.PublishAsync(new PlayBackTrackChangedEvent(userId, session.Version), cancellationToken);

            return await SaveCommandAsync(receiptId, fingerprint, cancellationToken);
        }

        async Task RemoveUnavailableEntriesAsync(PlayBackState state, CancellationToken cancellationToken)
        {
            if (state.Items.Count == 0)
                return;

            var trackIds = state.Items.Select(item => item.TrackId).Distinct().ToArray();
            var availableTrackIds = await database.Tracks
                .WherePlayable()
                .Where(track => trackIds.Contains(track.Id))
                .Select(track => track.Id)
                .ToListAsync(cancellationToken);

            var availableTracks = availableTrackIds.ToHashSet();

            state.Items.RemoveAll(item =>
                item.Id != state.CurrentEntryId && !availableTracks.Contains(item.TrackId));
        }

        async Task<ErrorOr<Success>> ValidateCurrentTrackAsync(
            PlayBackState state,
            CancellationToken cancellationToken)
        {
            if (!state.CurrentEntryId.HasValue)
                return new Success();

            var currentTrackId = state.Items.Single(item => item.Id == state.CurrentEntryId).TrackId;
            var playableTrack = await database.Tracks
                .WherePlayable()
                .Where(track => track.Id == currentTrackId)
                .Select(track => new { track.DurationSeconds } )
                .SingleOrDefaultAsync(cancellationToken);

            if (playableTrack == null)
            {
                if (state.IsPlaying)
                    return Error.Conflict(description: "Current track is no longer available. Select another entry.");

                state.PositionSeconds = 0;
                return new Success();
            }

            var maximumPosition = Math.Max(0, playableTrack.DurationSeconds);
            state.PositionSeconds = Math.Clamp(state.PositionSeconds, 0, maximumPosition);
            return new Success();
        }

        async Task<ErrorOr<Success>> SaveCommandAsync(
            string receiptId,
            string fingerprint,
            CancellationToken cancellationToken)
        {
            database.PlayBackCommandReceipts.Add(new PlayBackCommandReceipt
            {
                Id = receiptId,
                FingerPrint = fingerprint
            } );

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

        async Task<ErrorOr<bool>> CheckReceiptAsync(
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
                return Error.Conflict(description: "Command ID was already used for a different command.");

            return true;
        }

        async Task<ErrorOr<Success>> ResolveConflictAsync(
            string receiptId,
            string fingerprint,
            string description,
            CancellationToken cancellationToken)
        {
            var replay = await CheckReceiptAsync(receiptId, fingerprint, cancellationToken);

            if (replay.IsError)
                return replay.Errors;

            if (replay.Value)
                return new Success();

            return Error.Conflict(description: description);
        }

    }
}
