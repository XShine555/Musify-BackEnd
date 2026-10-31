using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Responses;
using Musify.Domain.Entities;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackService(IDatabase database, PlayBackContextResolver resolver)
    {
        static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            AllowOutOfOrderMetadataProperties = true
        };

        public async Task<long> GetVersionAsync(long userId, CancellationToken cancellationToken)
        {
            return await database.PlayBackSessions
                .AsNoTracking()
                .Where(session => session.UserId == userId)
                .Select(session => (long?)session.Version)
                .SingleOrDefaultAsync(cancellationToken) ?? 0;
        }

        public async Task<PlayBackSnapshot> GetAsync(long userId, CancellationToken cancellationToken)
        {
            var session = await database.PlayBackSessions
                .AsNoTracking()
                .SingleOrDefaultAsync(session => session.UserId == userId, cancellationToken);

            return await CreateSnapshotAsync(session, cancellationToken);
        }

        public async Task<ErrorOr<PlayBackSnapshot>> ExecuteAsync(
            long userId,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            if (command.CommandId == Guid.Empty || command.DeviceId == Guid.Empty || command.ExpectedVersion < 0)
            {
                return Error.Validation(description: "Command ID, device ID and a nonnegative version are required.");
            }

            if (command.Operation == null) return Error.Validation(description: "Unknown playback command.");

            var receiptId = $"{userId}:{command.CommandId}";
            var fingerprint = CreateFingerprint(command);
            var receipt = await database.PlayBackCommandReceipts
                .AsNoTracking()
                .SingleOrDefaultAsync(receipt => receipt.Id == receiptId, cancellationToken);

            if (receipt != null)
            {
                if (receipt.Fingerprint != fingerprint) return Error.Conflict(description: "Command ID was already used for a different command.");

                return await GetAsync(userId, cancellationToken);
            }

            var session = await database.PlayBackSessions
                .SingleOrDefaultAsync(session => session.UserId == userId, cancellationToken);

            if ((session?.Version ?? 0) != command.ExpectedVersion)
            {
                return Error.Conflict(description: "Queue version changed. Reload before issuing another command.");
            }

            List<QueueEntry> resolvedEntries = [];
            var operation = command.Operation;

            if (operation.Type == PlayBackCommandType.Start || operation.Type == PlayBackCommandType.Insert)
            {
                var context = operation.Type == PlayBackCommandType.Start
                    ? ((StartPlayBackOperation)operation).Context
                    : ((InsertPlayBackOperation)operation).Context;

                var resolution = await resolver.ResolveAsync(userId, context, cancellationToken);

                if (resolution.IsError) return resolution.Errors;

                resolvedEntries = resolution.Value;
            }

            var state = ReadState(session);

            if (session == null && operation.Type == PlayBackCommandType.Insert) state.ActiveDeviceId = command.DeviceId;

            if (operation.Type == PlayBackCommandType.Next || operation.Type == PlayBackCommandType.Ended)
            {
                await RemoveUnavailableEntriesAsync(state, cancellationToken);
            }

            var applicationResult = PlayBackQueue.Apply(state, command, resolvedEntries, DateTime.UtcNow);

            if (applicationResult.IsError) return applicationResult.Errors;

            var trackValidation = await ValidateCurrentTrackAsync(state, cancellationToken);

            if (trackValidation.IsError) return trackValidation.Errors;

            session ??= CreateSession(userId);

            var saveResult = await SaveSessionAsync(session, state, receiptId, fingerprint, cancellationToken);

            if (saveResult.IsError) return saveResult.Errors;

            return await CreateSnapshotAsync(session, cancellationToken);
        }

        async Task RemoveUnavailableEntriesAsync(PlayBackState state, CancellationToken cancellationToken)
        {
            var trackIds = state.Items.Select(item => item.TrackId).Distinct().ToArray();
            var availableTrackIds = await database.Tracks
                .Where(track => trackIds.Contains(track.Id)
                    && track.LifeCycleStatus == LifeCycleStatus.Active
                    && track.Audio.TranscodeStatus == ProcessingStatus.Completed)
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
            if (!state.CurrentEntryId.HasValue) return new Success();

            var currentTrackId = state.Items.Single(item => item.Id == state.CurrentEntryId).TrackId;
            var durationSeconds = await database.Tracks
                .Where(track => track.Id == currentTrackId
                    && track.LifeCycleStatus == LifeCycleStatus.Active
                    && track.Audio.TranscodeStatus == ProcessingStatus.Completed)
                .Select(track => (double?)track.DurationSeconds)
                .SingleOrDefaultAsync(cancellationToken);

            if (durationSeconds == null && state.IsPlaying)
            {
                return Error.Conflict(description: "Current track is no longer available. Select another entry.");
            }

            state.PositionSeconds = Math.Clamp(state.PositionSeconds, 0, Math.Max(0, durationSeconds ?? 0));

            return new Success();
        }

        PlayBackSession CreateSession(long userId)
        {
            var session = new PlayBackSession { UserId = userId };
            database.PlayBackSessions.Add(session);

            return session;
        }

        async Task<ErrorOr<Success>> SaveSessionAsync(
            PlayBackSession session,
            PlayBackState state,
            string receiptId,
            string fingerprint,
            CancellationToken cancellationToken)
        {
            session.Version++;
            session.State = JsonSerializer.Serialize(state, JsonOptions);

            database.PlayBackCommandReceipts.Add(new PlayBackCommandReceipt
            {
                Id = receiptId,
                Fingerprint = fingerprint,
                CreatedAt = DateTime.UtcNow
            });

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Error.Conflict(description: "Queue changed concurrently. Reload the queue.");
            }
            catch (DbUpdateException exception) when ((exception.InnerException as DbException)?.SqlState == "23505")
            {
                // Racing first inserts and duplicate receipts are unique-key conflicts.
                return Error.Conflict(description: "Queue changed concurrently. Reload the queue.");
            }

            return new Success();
        }

        async Task<PlayBackSnapshot> CreateSnapshotAsync(
            PlayBackSession? session,
            CancellationToken cancellationToken)
        {
            var state = ReadState(session);
            var trackIds = state.Items.Select(item => item.TrackId).Distinct().ToArray();

            var tracks = await database.Tracks
                .AsNoTracking()
                .Where(track => trackIds.Contains(track.Id))
                .Select(track => new QueueTrack(
                    track.Id,
                    track.Title,
                    track.Owner.Name,
                    track.OwnerUserId.ToString(),
                    track.DurationSeconds))
                .ToListAsync(cancellationToken);

            return new PlayBackSnapshot(session?.Version ?? 0, state, tracks);
        }

        static PlayBackState ReadState(PlayBackSession? session)
        {
            if (session == null) return new PlayBackState();

            var storedState = JsonNode.Parse(session.State) as JsonObject;

            if (storedState == null) throw new JsonException("Stored playback state must be an object.");

            // Normalize the removed legacy wire value only when restoring persisted sessions.
            if (storedState["repeat"]?.GetValue<string>() == "Queue")
            {
                storedState["repeat"] = nameof(RepeatMode.Off);
            }

            return storedState.Deserialize<PlayBackState>(JsonOptions)
                ?? throw new JsonException("Stored playback state cannot be null.");
        }

        static string CreateFingerprint(PlayBackCommand command)
        {
            var serializedCommand = JsonSerializer.Serialize(command, JsonOptions);
            var commandBytes = Encoding.UTF8.GetBytes(serializedCommand);

            return Convert.ToHexString(SHA256.HashData(commandBytes));
        }
    }
}
