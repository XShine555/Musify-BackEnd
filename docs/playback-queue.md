# Server playback queue

The API owns one persistent playback session per authenticated user. Session metadata and typed source-context fields are stored in columns in `PlayBackSessions`. Every queue occurrence, including repeated tracks, is stored as a separate ordered row in `PlayBackQueueEntries`. Selection-context track IDs are stored in ordered `PlayBackContextSelectionTracks` rows. Playback state and source context do not use JSON columns. The existing streaming and listening-history contracts remain separate.

`PlayBack:MaximumItems` limits the number of entries in a resolved context and the total queue size after an insertion. The API ships with a limit of 10,000. Override it with the API environment variable `PlayBack__MaximumItems`. The API validates the setting at startup.

`PlayBack:DevicePresenceSeconds` sets how long a device stays online after its last heartbeat. The default is 45 seconds, the accepted range is 5 to 3600, and the API validates it at startup. Override it with `PlayBack__DevicePresenceSeconds`. The worker deletes devices that have not been seen for `Workers__PlayBackDeviceRetentionDays` days (default 30, range 1 to 365) every day at 04:15 UTC.

`PlayBackCommandExecutor` loads queue rows in position order for queue operations. Checkpoints load only the current entry to validate the command and update session progress without rewriting queue rows. Clients can send a `Checkpoint` command to `POST /PlayBack/Queue/Checkpoint` for a `204 No Content` acknowledgment without a full queue read. A successful acknowledgment means the command advanced the supplied version by one, including when the server deduplicates a retry. On conflict, clients reload the queue. `POST /PlayBack/Queue/Commands` continues to return a full snapshot after the command succeeds. Queue mutations synchronize ordered rows in the same save transaction as the session version and command receipt.

## Database rollout

Apply `AddPlayBackDevices` before deploying the backend that registers devices. It is additive: it only creates the `PlayBackDevices` table (key `UserId`, `DeviceId`) and an index on `LastSeenAt`, so older API instances keep working during rollout. No migration has been applied to a deployed database from this change.

Apply `AddPlayBackCommandReceiptUpdatedAt` before deploying the backend that writes receipt audit timestamps. It initializes existing receipts from `CreatedAt` and supplies a database default for inserts from older instances during rollout.

`UseNoneForPlayBackContextEnums` backfills absent context kinds and library sorts to `None` and makes both columns required. Stop older API instances before applying it, then start the updated API. Existing context and sort values keep their numeric representation.

## Code responsibilities

The feature follows the Application layout documented in [architecture.md](architecture.md):

```text
Core/Musify.Application/PlayBack/
  ExecutePlayBack.cs
  GetPlayBackSnapShot.cs
  SavePlayBackCheckpoint.cs
  Extensions/
    PlayBackTrackQueryExtension.cs
  Models/
    Enums/
      PlayBackCommandType.cs
      QueuePlacement.cs
    PlayBackCommand.cs
    PlayBackCommandMetadata.cs
    Contexts/
      PlayBackContext.cs
      ... specific Playlist, Album, Mix, Favorites, Library, Track and Selection contexts
    Operations/
      PlayBackOperation.cs
      ... specific Start, Insert, Next, Settings, Checkpoint and other operations
    Starts/
      PlayBackStart.cs
      ... Beginning, Track and SourceItem selections
    Settings/
      PlayBackSetting.cs
      ... Repeat and Shuffle changes
    PlayBackState.cs
    QueueEntry.cs
  Responses/
    PlayBackSnapShot.cs
    PlayBackDeviceInfo.cs
    QueueTrack.cs
  Services/
    PlayBackContextResolver.cs
    PlayBackQueue.cs
    PlayBackCommandExecutor.cs
    PlayBackSnapShotReader.cs
    PlayBackStateStore.cs
    PlayBackDeviceStore.cs
```

`Models` contains a command envelope with shared command metadata, specific operations and contexts, explicit start selections/settings changes, and queue state. Checkpoint commands use the shared metadata with a required checkpoint operation. `Responses` contains the snapshot and track metadata returned to clients. `Services` contains command execution, context resolution, queue behavior, snapshot reading, and persistence mapping. Each independently meaningful type has its own named file and uses the namespace matching its folder.

`PlayBackCommandExecutor`, `PlayBackContextResolver`, `PlayBackSnapShotReader`, `PlayBackStateStore`, and `PlayBackDeviceStore` are scoped so they share the same database context within an operation. `PlayBackQueue` is a singleton. It keeps no session state and applies commands to the state passed by the caller. The command handler reads the response snapshot after the write executor succeeds; the checkpoint handler returns the write result directly.

Application uses the Domain enums directly for context kind, library sort, repeat mode, and queue entry origin. JSON models keep their string representation, and EF Core stores the existing numeric values.

Required operation data is non-nullable. Nullable state fields retain their real meaning: an empty session has no current entry or owner, an explicitly assembled queue may have no originating context, and a standalone entry has no external source occurrence.

`PlayBackCommandExecutor` coordinates commands and commits the session, receipt, and any outbox event together. `PlayBackStateStore` translates between playback state and the tracked session, queue, and selection rows. `PlayBackSnapShotReader` builds a consistent snapshot for queries and command responses. `PlayBackContextResolver` resolves each source and filters availability. `PlayBackQueue` applies in-memory queue rules. `PlayBackEndpoints` maps HTTP requests to Mediator commands and queries, and `PlayBackHub` owns SignalR connection lifetime and per-user groups. Database entities remain in Domain and EF mappings remain in Infrastructure. Before the state store persists a session, the Domain entity validates finite nonnegative position, nonnegative revisions, and that an active session has a current queue entry. Operation dispatch and policy remain in Application because they consume its command payloads and configuration.

Keep validation, resolution, mutation and persistence as distinct readable blocks. Do not recombine the contracts into a catch-all file or compress several actions onto one line. Follow the one-class-per-file rule and its narrowly justified exceptions in [AGENTS.md](../AGENTS.md).

## Context resolution

`Start` resolves a context on the server and replaces the queue atomically:

| Type | Source and order |
| --- | --- |
| Playlist | Accessible active playlist, by position and entry ID |
| Album | Active album, by track number and entry ID |
| Mix | Current user's mix, by position and entry ID |
| Favorites | Current user's favorites, newest first with an ID tie-breaker |
| Library | Current user's library, `Title` or `Newest` sorting with an ID tie-breaker |
| Track | One specified track, without automatic continuation |
| Selection | Explicit ordered track IDs, for filtered lists and search results |

Only active tracks with completed audio are included. Explicit track selections containing unavailable IDs are rejected. Empty contexts are rejected without replacing the current session. Contexts and queues are limited to 10,000 entries; larger contexts fail rather than being silently truncated. `startItemId` identifies an exact source occurrence; `trackId` selects its first occurrence. A selected item outside the resolved context is rejected.

The snapshot is independent of subsequent playlist edits and mix regeneration. Next/Ended discard unavailable noncurrent entries before advancing. Streaming rechecks track lifecycle and audio availability. Radio recommendations and automatic library continuation are deferred; a standalone track stops unless repeat is enabled or items are explicitly added.

## API

All routes require authentication and derive the user from the identity, never from a request user ID.

- `GET /PlayBack/Queue`: authoritative snapshot and track metadata.
- `POST /PlayBack/Queue/Commands`: execute a versioned command and return the committed snapshot.
- `GET /PlayBack/Devices`: online devices of the current user (`id`, `name`, `type` as `Web`, `Desktop` or `Mobile`, and `isActive`), ordered by connection time. `isActive` is computed from the session's active device.
- `/PlayBack/Hub`: authenticated SignalR hub. On connection, the server sends `QueueSnapshot` with the current snapshot. After a committed command changes the queue, ownership, or playback controls, the server sends `QueueChanged` with the new version to every connection for that user. Clients fetch `GET /PlayBack/Queue` when the notification version is newer than their snapshot.

Every command includes a unique `commandId`, `expectedVersion`, `deviceId` and a required `operation`. The operation's `type` selects its specific payload. Supported types are `Start`, `Insert`, `Next`, `Ended`, `Previous`, `Select`, `Remove`, `Move`, `MoveToEnd`, `Clear`, `Settings`, `TakeOver`, `Checkpoint`, `Seek`, `SetPlaying` and `Transfer`.

```json
{
  "commandId": "11111111-1111-1111-1111-111111111111",
  "expectedVersion": 5,
  "deviceId": "22222222-2222-2222-2222-222222222222",
  "operation": {
    "type": "Next",
    "expectedEntryId": "33333333-3333-3333-3333-333333333333"
  }
}
```

Start requires a context and `start` selection (`Beginning`, `Track` with `trackId`, or `SourceItem` with `sourceItemId`). Settings requires a nonempty `changes` array containing distinct Repeat/Shuffle changes, each with its required value. Checkpoint requires `expectedEntryId`, `positionSeconds` and `isPlaying`; Seek and SetPlaying change only their named value. Move requires a destination `beforeEntryId`; MoveToEnd explicitly represents the end destination.

The API Host validates request structure and values before dispatch. Application services enforce queue limits, device ownership, version checks, access, and track availability. Only the typed command envelope with a required `operation` is accepted. The previous flat `type` format is rejected; clients must send explicit operations and selections. Existing stored contexts remain readable. Receipts use the canonical fingerprint format described in [Playback command fingerprints](playback-fingerprints.md).

`Insert` resolves a context with placement `Next` or `End`. Next inserts precede existing upcoming items. Only upcoming entries can be moved or removed. `Clear` removes upcoming entries, preserving the current track and played entries. Repeat accepts `Off` or `Track` only. Repeat never loops the queue: Off stops at the end, while Track restarts the current entry on Ended. Manual Next advances even in repeat-track mode. Shuffle persists an actual upcoming order and keeps explicit next entries first; disabling it restores the remaining source order.

Command/context types, placements, library sorting, origins and repeat are typed enums in C#. JSON uses named string discriminators; numeric enum input and unknown values are rejected. Omit a Repeat change to leave that mode unchanged; an explicit Repeat change requires a value. Queue logic uses explicit equality and null comparisons, following the shared C# rules in [AGENTS.md](../AGENTS.md).

Next, Ended and Checkpoint include `expectedEntryId`. This prevents a late event from acting on a different track. Queue version is an EF concurrency token. Session updates and command receipts commit in one SaveChanges transaction. The same command ID and payload are deduplicated even after the expected version becomes stale; reusing the ID with a different payload fails. Clients reload on `409`. Explicit SetPlaying, Seek and Settings controls may retry once against the refreshed version. Queue edits may retry once only when the control state is unchanged and the conflict came from progress alone. Checkpoint and Ended reports are never replayed against a newer version. Infrastructure failures remain server failures rather than being reported as version conflicts.

## Devices and transfer

Devices are a presence registry, not part of the playback session. The hub exposes `RegisterDevice(request)` (device ID, name of 1 to 100 characters, and type), `Heartbeat(deviceId)` and `UnregisterDevice(deviceId)`; the user always comes from the authenticated claims. `RegisterDevice` is an upsert that also refreshes presence. A device is online while its `LastSeenAt` is within `PlayBack:DevicePresenceSeconds`. `OnDisconnectedAsync` deliberately does nothing to the registry, because SSE and token-renewal reconnects would make devices flicker; a closed tab either unregisters explicitly or goes offline when its heartbeat stops. A connection that never registers is an observer and keeps working, which keeps Native compatible. `Heartbeat` for an unknown device fails so the caller can register again.

`PlayBackDevicesChangedEvent(UserId)` travels through the same outbox, MassTransit and RabbitMQ path as `PlayBackTrackChangedEvent`; `PlayBackDevicesChangedConsumer` sends `DevicesChanged` without payload to the user's hub group. It is published when a device registers for the first time or comes back online, is unregistered, changes its name or type, or when a committed queue command changes the active device. Ordinary heartbeats and re-registrations with unchanged values do not publish it. Clients fetch `GET /PlayBack/Devices` after the notification.

`Transfer` carries a required `targetDeviceId`. It requires a current entry and a target that is registered and online for the same user; otherwise it fails with a conflict before changing the session. It sets the active device to the target and keeps the playing state. The elapsed time of a playing session is projected into the position, and the executor clamps it to the track duration. The position revision advances only when the active device changes. Any device of the user may send it, and unlike `TakeOver` it does not pause. It is a queue-level operation and publishes both notifications.

`Start` keeps the current active device when it is a different device that is registered and online (playback starts there, as in Spotify Connect). Otherwise the commanding device becomes active. `PlayBackQueue` stays a stateless singleton: the executor looks up the presence fact and passes it to `Apply` as `isActiveDeviceOnline`.

Start (unless an online remote device already owns the session), TakeOver and Transfer set device ownership. Only Checkpoint and Ended require the active device; other authenticated clients of the same user may control pause/resume, seeking, settings and queue edits without changing the audio device. TakeOver preserves position and pauses the session. The web client never starts audio during restoration; observing clients display the shared playback state and normal resume controls the existing audio device. The web client's device picker moves playback with Transfer; TakeOver remains for compatibility and for claiming an unowned or offline session. SignalR announces ownership changes and queue edits so other tabs can refresh and a previous owner can pause. Audio is rendered only by the owning client; this is not synchronized multiroom audio. PlayBack status is the last reported state, not proof that a disconnected device is still playing. A remote pause projects the last playing position to the command time and clamps it to the track duration. Volume and mute remain device-local.

SignalR sends `QueueChanged` for queue commands, takeover, seek, and play/pause changes. A periodic checkpoint that only updates position skips the broadcast. New connections still receive `QueueSnapshot`. Playback notifications are delivered through RabbitMQ after the session, queue rows, command receipt and outbox message commit together. Each API instance has its own RabbitMQ consumer endpoint, so every API instance can relay changes to its local SignalR clients without database polling. The WebApp BFF connects to the authenticated Hub server-to-server and relays snapshots through its existing same-origin SSE endpoint, keeping access tokens on the server. The network path from the BFF to the API must allow WebSocket upgrades. PlayBack checkpoints are sent every 15 seconds while playing and on explicit pause/seek/page lifecycle notifications. Abrupt termination can lose the last checkpoint interval.

Snapshots include a persisted `positionRevision`. Explicit seeks, selection/navigation/restarts and play-state transitions advance it; ordinary progress checkpoints and settings/queue edits do not. The owning browser applies a changed revision to native audio even when the queue entry ID is unchanged. SSE reconnects can therefore recover a missed seek or restart without interrupting audio for an ordinary settings update.

## Rollout and verification

1. Apply migrations through `20261101000000_NormalizePlayBackQueue` using the existing migration deployment process. This migration deliberately drops existing playback sessions and command receipts, then creates the relational queue tables. Existing queue contents and retry receipts are discarded; they are not converted from the old JSON state.
2. Deploy clients that send the required `operation` envelope before removing support for flat commands. Coordinate the destructive session reset with the API and WebApp rollout. Stop old API instances before applying the migration, then start the updated API and deploy the updated WebApp BFF. No new environment variables or external services are required.
3. Verify playlist start at a chosen track, explicit next/append, shuffle, repeat, reload restoration, queue-row persistence, checkpoints, and track-change notifications.

API integration tests apply the migrations to an isolated PostgreSQL container and require Docker. Application tests use SQLite for context resolution, relational queue persistence and command semantics. The worker deletes command receipts older than seven days each day at 04:00 UTC. Set `Workers__PlayBackReceiptRetentionDays` on the worker to override the retention period. After expiry, a replay of a committed command receives a stale-version conflict. Apply the receipt creation-date index migration before deploying the worker to keep cleanup efficient.

Apply `20261110011406_AddPlayBackPositionRevision` before deploying this API revision, then deploy WebApp with its regenerated playback contract. This additive migration initializes existing sessions to revision zero and preserves their queue contents. No database migration was applied to a deployed environment during implementation.

Verification for remote controls: both builds and the frontend type check passed; backend playback application tests (36) and PostgreSQL API/reader tests (22) passed. The PostgreSQL tests ran in an isolated Linux SDK container because the Windows Testcontainers runner cannot reach the WSL Docker socket. Frontend tests cover independent audio devices and the SignalR-to-SSE relay; compiled-server smoke checks passed. The repository-wide frontend formatter still reports an existing unrelated issue in PendingWork.md. Real deployed browser/gateway/broker behavior remains a deployment check.

`PlayBackState` is a mutable application model with public setters and a nullable `UpdatedAt` for an untouched session. It has no JSON attributes. Persistence still requires the timestamp established by a successful command; the database timestamp remains required.

The Web API owns playback request/response DTOs under `DataTransferObjects/PlayBack`, including nested operations, contexts, starts, settings and queue entries. HTTP request validation runs on API DTOs before mapping to application commands. HTTP responses and initial SignalR snapshots are mapped to constructor-based API response records, copying queue/context collections. JSON polymorphism and strict enum converters belong to the API. `PlayBackCommandFingerPrint` computes a versioned canonical binary fingerprint in the application service layer, independently of API DTOs or JSON metadata. The undeployed JSON fingerprint implementation was replaced directly without compatibility code. See [Playback command fingerprints](playback-fingerprints.md) for the persisted byte contract and tests. Routes, discriminator strings and JSON field names are unchanged; regenerate the WebApp OpenAPI types because schema component names now describe DTOs. No additional database migration is required.
