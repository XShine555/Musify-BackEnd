# Architecture

## Principles

- Layers: Domain and Application never depend on Infrastructure. Infrastructure implements the interfaces in `Application/Contracts`. Hosts compose the layers and hold every web concern.
- Every use case is a CQRS command or query handled through the mediator and returning its own result union, whose first case is the success payload and whose other cases are the error records in `Application/Shared/Results`. Each endpoint switches over the union, returns the success case, and maps error cases to HTTP status codes through `ResultHttpExtensions.ToHttpResult`.
- The API validates request structure before dispatch. Application and Domain enforce business rules.
- Large bytes never touch the API. Uploads go client to S3 through presigned URLs, and audio goes through the streaming gateway. The API only moves metadata and issues permissions.
- Heavy work is asynchronous. A handler publishes an event, and the worker processes it with compensation (MassTransit routing slips and sagas).
- Persisted entities are grouped by business area in `Domain/Entities`. Mapping that annotations cannot express lives in Infrastructure, in one `<Area>ModelConfiguration` per area.

## Components

| Component | Responsibility |
|---|---|
| `Musify.Api` | REST API. Authorizes requests, issues presigned URLs and stream tickets. |
| `Musify.StreamingGateway` | Reverse proxy (YARP) that validates a stream ticket and serves audio from SeaweedFS. Scales with byte traffic and keeps SeaweedFS private. |
| `Musify.Worker` | Consumes events: transcodes audio, generates thumbnails, runs cleanup jobs. |
| Domain, Application, Infrastructure | Business logic and shared implementations used by the API and the worker. |

PostgreSQL, RabbitMQ, SeaweedFS, Zitadel and Jaeger are shared infrastructure owned by the VPS Services repository.

## Main flows

### Uploading a track

1. `POST /tracks/upload-urls` creates upload intents (reservations) and returns presigned PUT URLs for the image and the audio.
2. The client uploads straight to storage.
3. `POST /tracks` sends the intent ids. The API validates them, creates the track and publishes `CreateTrackResourcesEvent`.
4. The worker moves the originals, generates thumbnails, transcodes the audio and updates the processing status.

See [media-processing.md](media-processing.md) and [storage.md](storage.md).

### Editing metadata and pictures

- Albums, playlists and tracks share one contract. `PUT` replaces all editable metadata, so every field is required except those that mean "absent" in the domain (album or playlist `description`, album `releaseYear`), which `null` clears.
- The picture is not part of that replacement. `PATCH /<resource>/{id}/image` takes `imageIntentId` from a picture-only upload URL and starts the picture workflow in the worker.
- Track audio is not editable.
- A track or playlist that is being removed cannot be edited or deleted again: owner and administration routes answer 409.
- `updatedAt` also changes when the picture or the audio does, so clients can use it as the version of a cover.

### Search and lists

- `GET /tracks`, `/albums`, `/playlists` and `/users` accept a search text. Results are ordered by closeness: the exact name, then names that start with the text, then the rest. Between equally close tracks the most played one comes first.
- Lists accept `pageNumber` from 1 and `pageSize` (or `limit`) from 1 to 100, and return 400 for other values (`Shared/Paging`). `GET /tracks/users/{userId}` and `GET /notifications` adjust them instead.
- `GET /playlists` searches the public playlists of every user. Albums and playlists carry the name of their owner, and users their number of followers. The administrator role of a user is never published there.
- Track counts, generated covers, mixes and the listening history leave out tracks that failed or are being removed.
- `GET /users/{id}/listening-history`, `/listening-stats` and `/last-listened-track` only answer the user they belong to, and 403 to any other.
- The tracks of a playlist and the liked tracks carry `addedAt`, the date they entered that list.
- `GET /playlists/featured` returns the playlist an administrator chose for Home, with its duration and its most played tracks. It answers 404 while none is chosen.

### Administration

`/admin` routes (`AdminEndpoints` and one `Admin<Resource>Endpoints` per resource, `Administrator` policy) list content across users, edit it and delete it. Use cases live in `Application/Administration`; the shared change rules live in each feature's `Services` (`TrackChangeService`, `PlayListChangeService`, `AlbumChangeService`, `TrackPictureService`, `PlayListPictureService`, `AlbumPictureService` for covers, and `TrackCoAuthorRemover`, `PlayListCoAuthorRemover` for co-authors) so owner and admin changes cannot drift. Every mutation requires a reason and writes an `AdminActivity` row in the same save. Storage usage comes from `StorageUsageJob` snapshots, never from a request. See [administration.md](administration.md).

### Co-authors and notifications

Tracks and playlists can have co-authors who join through an invitation. The permission rules are centralized in `TrackAccess` and `PlayListAccess`, and every step of the invitation flow adds a notification to the same save as the change through `NotificationPublisher`. See [co-authors.md](co-authors.md) and [notifications.md](notifications.md).

### Playback

1. `GET /tracks/{id}/stream` returns the audio URL and an RS256 ticket scoped to the track's folder.
2. The player requests the audio with the ticket (`?t=` or `X-Stream-Ticket`) using HTTP range requests.
3. The gateway validates the ticket and proxies the filer.

See [streaming.md](streaming.md) and [playback-queue.md](playback-queue.md).

### Authentication

The client signs in with Zitadel and sends the JWT. The API validates it and syncs the local user on every validated token. See [authentication.md](authentication.md).

## Contracts

- Playback transport contracts (commands, snapshots, polymorphic payloads) live in `Hosts/Musify.Api/DataTransferObjects/PlayBack`. Application playback models carry no JSON annotations. Command receipts use a versioned binary fingerprint: see [playback-fingerprints.md](playback-fingerprints.md).
- User ids are `long` inside the backend and decimal strings in API responses, so ids above JavaScript's safe integer limit stay exact. Mapping is done in `Hosts/Musify.Api/Mappers`. Other numbers keep their numeric type.
- The OpenAPI document is generated at runtime and not checked in. To regenerate the WebApp client types, run the API and then `npm run gen:api` in WebApp.
