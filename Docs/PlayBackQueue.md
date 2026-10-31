# Server playback queue

The API owns one persistent playback session per authenticated user. A session stores an ordered JSON snapshot of queue entries, the current entry, settings, active device and the last playback checkpoint. Each occurrence has a separate entry ID, including repeated tracks. The existing streaming and listening-history contracts remain separate.

## Code responsibilities

The feature follows the Application layout documented in [Architecture.md](Architecture.md):

```text
Core/Musify.Application/PlayBack/
  Models/
    Enums/
      LibrarySort.cs
      PlayBackCommandType.cs
      PlayBackContextType.cs
      QueuePlacement.cs
      RepeatMode.cs
    PlayBackCommand.cs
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
    PlayBackSnapshot.cs
    QueueTrack.cs
  Services/
    PlayBackContextResolver.cs
    PlayBackQueue.cs
    PlayBackService.cs
```

`Models` contains a four-field command envelope, specific operations and contexts, explicit start selections/settings changes, and queue state. `Responses` contains the snapshot and track metadata returned to clients. `Services` contains orchestration, context resolution and queue behavior. Each independently meaningful type has its own named file and uses the namespace matching its folder.

Required operation data is non-nullable. Nullable state fields retain their real meaning: an empty session has no current entry or owner, an explicitly assembled queue may have no originating context, and a standalone entry has no external source occurrence.

`PlayBackService` coordinates commands, validates the current track and persists the session and receipt. `PlayBackContextResolver` resolves each source through a focused method and filters availability. `PlayBackQueue` applies in-memory queue rules through separate operations. `PlayBackEndpoints` maps and adapts HTTP requests; `PlayBackEventStream` owns SSE framing and connection lifetime. Database entities remain in Domain and EF mappings remain in Infrastructure.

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
- `GET /PlayBack/Events`: SSE snapshots after committed version changes, with an initial snapshot on every connection.

Every command includes a unique `commandId`, `expectedVersion`, `deviceId` and a required `operation`. The operation's `type` selects its specific payload. Supported types are `Start`, `Insert`, `Next`, `Ended`, `Previous`, `Select`, `Remove`, `Move`, `MoveToEnd`, `Clear`, `Settings`, `TakeOver`, `Checkpoint`, `Seek` and `SetPlaying`.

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

The API reader rejects missing/null required fields and unrelated fields. The HTTP-only `LegacyPlayBackCommandAdapter` still accepts the previous flat `type` format, translating omitted fields into explicit operations and selections. Application code never consumes that optional bag. Existing stored contexts remain readable. A retry using a command ID whose receipt was fingerprinted by the older format may return conflict; it is never replayed and the client reloads authoritative state.

`Insert` resolves a context with placement `Next` or `End`. Next inserts precede existing upcoming items. Only upcoming entries can be moved or removed. `Clear` removes upcoming entries, preserving the current track and played entries. Repeat accepts `Off` or `Track` only. Repeat never loops the queue: Off stops at the end, while Track restarts the current entry on Ended. Manual Next advances even in repeat-track mode. Shuffle persists an actual upcoming order and keeps explicit next entries first; disabling it restores the remaining source order.

Command/context types, placements, library sorting, origins and repeat are typed enums in C#. JSON uses named string discriminators; numeric enum input and unknown values are rejected. Omit a Repeat change to leave that mode unchanged; an explicit Repeat change requires a value. The removed legacy persisted repeat value `Queue` is normalized to `Off` when restoring an older session; it is not accepted in incoming commands. Queue logic uses explicit equality and null comparisons, following [CSharpConventions.md](CSharpConventions.md).

Next, Ended and Checkpoint include `expectedEntryId`. This prevents a late event from acting on a different track. Queue version is an EF concurrency token. Session updates and command receipts commit in one SaveChanges transaction. The same command ID and payload are deduplicated even after the expected version becomes stale; reusing the ID with a different payload fails. Clients reload on `409` and must not automatically replay a stale mutation. Infrastructure failures remain server failures rather than being reported as version conflicts.

Start and TakeOver explicitly acquire device ownership. Other commands require that device. TakeOver preserves position and pauses the session. The web client restores paused and acquires playback when the user resumes. Other tabs observe the queue and pause local audio after ownership changes. Audio is rendered only by the owning client; this is not synchronized multiroom audio. PlayBack status is the last reported checkpoint, not proof that a disconnected device is still playing.

SSE checks the database version once per second and emits a keepalive every 15 checks. It therefore works across API instances without an in-memory event bus. Reconnects receive a full snapshot, so missed events are harmless. Reverse proxies must permit streaming responses and disable buffering for this route. Web clients access it through the authenticated same-origin BFF; tokens are never included in browser URLs. PlayBack checkpoints are sent every 15 seconds while playing and on explicit pause/seek/page lifecycle notifications. Abrupt termination can lose the last checkpoint interval.

## Rollout and verification

1. Apply migrations through `20261029163741_RenamePlayBack` using the existing migration deployment process. The original `20261029160115_AddPlaybackSessions` migration remains unchanged. The rename migration preserves queue and receipt data while renaming both tables and their primary keys to `PlayBack`.
2. Coordinate the table rename with the API rollout: stop API instances using the old table names before applying it, then start the updated API and deploy WebApp. Old and new API binaries must not overlap across the table rename. No new environment variables or external services are required. Configuration keys and ASP.NET route matching are case-insensitive, preserving existing `Playback` configuration overrides and route requests.
3. Verify playlist start at a chosen track, explicit next/append, shuffle, repeat, reload restoration, clear, and takeover between two tabs.

The migration is not applied to an existing user database by the implementation task. API integration tests apply it to an isolated PostgreSQL container and require Docker. Application tests use SQLite for context resolution, persistence and command semantics. Command receipts are retained to preserve retry deduplication; monitor table growth. Any future retention policy must define and document its supported retry window before deleting receipts.
