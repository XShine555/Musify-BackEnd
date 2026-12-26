# Server playback queue

The API owns one persistent playback session per authenticated user. Session metadata and source context are columns in `PlayBackSessions`. Every queue occurrence, repeated tracks included, is an ordered row in `PlayBackQueueEntries`, and selected track ids are ordered rows in `PlayBackContextSelectionTracks`. There are no JSON columns. Streaming and listening history are separate.

## Configuration

- `PlayBack:MaximumItems`: maximum entries in a resolved context, and maximum context and manual entries after an insertion. Autoplay entries do not count. Default 10,000 (`PlayBack__MaximumItems`).
- `PlayBack:AutoplayEnabled`: server switch for automatic continuation. Default true.
- `PlayBack:AutoplayLowWaterMark`: continuation is added when fewer upcoming entries remain. Default 10, range 1-100.
- `PlayBack:AutoplayBatchSize`: tracks added each time. Default 20, range 1-100.
- `PlayBack:DevicePresenceSeconds`: how long a device stays online after its last heartbeat. Default 45, range 5-3600 (`PlayBack__DevicePresenceSeconds`).
- `Workers__PlayBackDeviceRetentionDays`: the worker deletes devices unseen for this many days. Default 30, range 1-365. Runs daily at 04:15 UTC.
- `Workers__PlayBackReceiptRetentionDays`: the worker deletes command receipts older than this. Default 7. Runs daily at 04:00 UTC. A replay of an expired receipt gets a stale-version conflict.

The API validates its settings at startup.

## Responsibilities

- `PlayBackCommandExecutor` coordinates a command and commits the session, queue rows, receipt and outbox event in one save.
- `PlayBackContextResolver` resolves a context to tracks. `PlayBackQueue` (a stateless singleton) applies in-memory queue rules to the state it is given.
- `PlayBackQueueOrder` keeps the upcoming sections in order. `PlayBackAutoplayRefiller` decides when to continue and `PlayBackAutoplaySelector` picks the tracks. `PlayBackContextTitleReader` names the context.
- `PlayBackStateStore` maps state to the tracked rows. `PlayBackSnapShotReader` builds snapshots. `PlayBackDeviceStore` keeps the device registry.
- `PlayBackEndpoints` maps HTTP to mediator commands and queries. `PlayBackHub` owns SignalR connections and per-user groups.
- Queue operations load rows in position order. Checkpoints load only the current entry.
- The Domain entity validates a session before it is saved (finite nonnegative position, nonnegative revisions, and an active session has a current entry).
- Nullable fields mean real absence: an empty session has no current entry or owner, an assembled queue may have no context, a standalone entry has no source occurrence.

## Context resolution

`Start` resolves a context on the server and replaces the queue atomically.

| Type | Source and order |
| --- | --- |
| Playlist | Accessible active playlist, by position and entry id |
| Album | Active album, by track number and entry id |
| Mix | The user's mix, by position and entry id |
| Favorites | The user's favorites, newest first |
| Library | The user's library, sorted by `Title` or `Newest` |
| Track | One track, followed by automatic continuation |
| Selection | Explicit ordered track ids (filtered lists, search results) |

- Only active tracks with completed audio are included. Unavailable tracks are left out. A context without playable tracks, or a start on an unavailable track, is rejected without touching the current session. A context larger than the limit fails instead of being truncated.
- `startItemId` identifies an exact source occurrence and `trackId` its first occurrence. A start outside the context is rejected.
- The queue is a snapshot: later playlist edits and mix regeneration do not change it. Next and Ended drop unavailable upcoming entries before advancing, and streaming rechecks availability.

## API

All routes require authentication and take the user from the identity.

- `GET /playback/queue`: authoritative snapshot.
- `POST /playback/queue/commands`: execute a versioned command, return the committed snapshot.
- `POST /playback/queue/checkpoint`: `Checkpoint` only, answering `204`. Success means the version advanced by one (also when a retry is deduplicated); on conflict, clients reload.
- `GET /playback/devices`: the user's online devices (`id`, `name`, `type` as `Web`, `Desktop` or `Mobile`, `isActive`).
- `/playback/hub`: SignalR. On connect the server sends `QueueSnapshot`. After a committed change to the queue, ownership or controls it sends `QueueChanged` with the new version to all the user's connections, and clients fetch the queue when that version is newer than theirs.
- Every API instance has its own temporary queues (`api-<machine>-<random>-play-back-...`) for the events behind these notifications. RabbitMQ deletes them when the instance disconnects; clients get the current state when they reconnect.

### Commands

A command has a unique `commandId`, `expectedVersion`, `deviceId` and a required `operation` whose `type` selects its payload: `Start`, `Insert`, `Next`, `Ended`, `Previous`, `Select`, `Remove`, `Move`, `MoveToEnd`, `Clear`, `Settings`, `TakeOver`, `Checkpoint`, `Seek`, `SetPlaying`, `Transfer`. The old flat format is rejected.

- `Start` needs a context and a start selection (`Beginning`, `Track`, `SourceItem`).
- `Settings` needs distinct `Repeat`, `Shuffle` and `Autoplay` changes, each with a value. Omit a change to leave it as is.
- `Checkpoint` needs `expectedEntryId`, `positionSeconds` and `isPlaying`. `Seek` and `SetPlaying` change only their value.
- `Move` needs a destination `beforeEntryId`. `MoveToEnd` is the end destination.
- Enums are named strings; numeric and unknown values are rejected.
- The Host validates structure. Application enforces limits, device ownership, versions, access and availability.

### Queue rules

Upcoming entries belong to a section, always in this order: `Manual` (added by the user), `Context` (from the started context), `Autoplay` (automatic continuation).

- `Start` replaces the context and autoplay entries and keeps the pending manual ones.
- `Insert` adds to the manual section, at its start (`Next`) or its end (`End`). `Clear` removes only the pending manual entries. Only upcoming entries can be moved or removed.
- `Move` keeps the entry's section when it still fits there, otherwise the entry joins the section of its destination. `MoveToEnd` goes to the end of the entry's own section.
- `Select` on a context or autoplay entry keeps the pending manual entries right after it.
- Repeat is `Off` or `Track`; it never loops the queue. Manual Next advances even with repeat track.
- Shuffle persists an actual order for every context entry that has not played, including those before the starting track. Disabling it continues in source order after the last context entry that played.
- The history keeps every context entry and the latest 50 played entries of the other sections.
- `Next`, `Ended` and `Checkpoint` carry `expectedEntryId`, so a late event cannot act on another track.

### Automatic continuation

- When fewer entries than the low-water mark remain, a batch is appended in the same save as the command. `Next` and `Ended` refill before advancing, so a session that stopped at its last entry continues. `Start`, `Select`, `Remove`, `Clear` and `Settings` refill afterwards. Checkpoints, seeks, play and pause, and reads never do.
- Candidates are any playable track in the catalog. They are ranked by the genres and artists of the context, then by the user's likes and favorite genres, minus what was heard in the last 24 hours, with some randomness. More than two consecutive tracks by one artist are avoided when there is an alternative.
- `PlayBackAutoplayTracks` records what was suggested since the last `Start`, so removed or skipped tracks do not come back. When the catalog is exhausted it repeats, leaving out what is queued and the latest tracks played. Playback stops only when no other track is playable.
- `isAutoplayEnabled` is a per-user setting that `Start` does not change. Turning it off removes the upcoming autoplay entries.
- Autoplay entries have `origin` `Track` and are recognized by `section`. New `origin` or context values would break released native clients, which reject unknown enum values.
- `contextTitle` names the playlist, album, mix or track. It is null for the other contexts and when the source is no longer visible.

### Versions and retries

- The queue version is an EF concurrency token. Session changes and the command receipt commit in one save.
- The same command id and payload is deduplicated even after the version goes stale. Reusing the id with a different payload fails. Clients reload on `409`.
- Seek, SetPlaying and Settings may retry once on the refreshed version. Queue edits may retry once only if the control state is unchanged and the conflict came from progress alone. Checkpoint and Ended are never replayed on a newer version.
- Receipts use the fingerprint in [playback-fingerprints.md](playback-fingerprints.md).

## Devices and ownership

- Devices are a presence registry, not part of the session. The hub exposes `RegisterDevice` (upsert that refreshes presence), `Heartbeat` and `UnregisterDevice`. A device is online while its `LastSeenAt` is within the presence window.
- Disconnecting does not change the registry, so reconnects do not flicker devices: a closed tab unregisters or times out. A connection that never registers is an observer. `Heartbeat` for an unknown device fails so the caller registers again.
- `PlayBackDevicesChangedEvent` goes through the same outbox, MassTransit and RabbitMQ path as track changes, and the consumer sends `DevicesChanged` to the user's hub group. It is published when a device first appears or returns, is unregistered, changes name or type, or when a command changes the active device. Plain heartbeats do not publish it.
- `Transfer` needs a `targetDeviceId` that is registered and online for the same user and a current entry, otherwise it conflicts. It makes the target active and keeps the playing state, projecting the elapsed time into the position (clamped to the duration). Any of the user's devices may send it, and unlike `TakeOver` it does not pause.
- `Start` keeps an online remote device as active; otherwise the commanding device becomes active. The executor passes the presence fact to the queue as `isActiveDeviceOnline`.
- `TakeOver` keeps the position and pauses. Only `Checkpoint` and `Ended` require the active device; other devices may pause, seek, change settings and edit the queue without moving the audio.
- Audio plays only on the owning client; this is not multiroom. Playback status is the last reported state, not proof that a disconnected device still plays. Volume and mute are device-local.

## Notifications

- `QueueChanged` is sent for queue commands, takeover, seek and play/pause. A checkpoint that only updates the position does not broadcast.
- Notifications are delivered through RabbitMQ after the database changes and the outbox message commit together. Each API instance has its own consumer endpoint and relays to its local SignalR clients, without database polling.
- The WebApp BFF connects to the hub server to server and relays snapshots over its same-origin SSE endpoint, so access tokens stay on the server. The path from the BFF to the API must allow WebSocket upgrades.
- Clients send checkpoints every 15 seconds while playing and on explicit pause, seek and page lifecycle events. An abrupt close can lose the last interval.
- Snapshots carry a persisted `positionRevision`. Explicit seeks, selection, navigation, restarts and play-state changes advance it; checkpoints, settings and queue edits do not. The owning browser applies a changed revision to native audio, so a reconnect recovers a missed seek.

## Transport contracts

Request and response DTOs live in `Hosts/Musify.Api/DataTransferObjects/PlayBack`, with polymorphism and strict enum converters owned by the API. Validation runs on the DTOs before they are mapped to application commands. Responses and initial SignalR snapshots are constructor-based records that copy collections. Application models carry no JSON attributes.
