# Architecture

## Principles

- **Clean architecture / layers**: Domain and Application do not depend on Infrastructure; Infrastructure implements their interfaces (`Application/Contracts`), and Hosts compose the layers. Keep web concerns (ASP.NET Core, HTTP context, routes, controllers, and HTTP-specific models) in the appropriate Host. A justified exception in Domain, Application, or Infrastructure must have its architectural reason and boundary documented.
- **Domain persistence**. Group persisted entities by business area under `Core/Musify.Domain/Entities`, with namespaces that match their folders. Each entity declares its existing database table with `[Table]`. Composite keys, indexes, and relationship rules that need EF Core's fluent API live in the Infrastructure context.
- **Request validation**. The API Host validates incoming request structure and values before dispatch. Application and Domain enforce business rules and invariants.
- **CQRS**: CQRS is required for backend use cases. Represent application operations as commands or queries handled through the established Mediator pattern and returning `ErrorOr<T>`; the API translates results into HTTP status codes. Supporting application services encapsulate behavior shared by a feature's entry points.
- **Heavy bytes never touch the API**: uploads use presigned URLs (client → S3) and playback goes through a dedicated reverse proxy (gateway → S3). The API only moves metadata and issues permissions.
- **Async processing**: creating a track doesn't transcode it on the spot. It publishes an event, and a worker does the heavy lifting, with compensation (MassTransit sagas/routing slips).

## Components

### Application feature layout

Organize Application code around business features, following `Tracks` and `PlayLists`. Command/query use-case files stay at the feature root with their handler when appropriate. Group contracts returned to clients under `Responses`. Features that need supporting state and context types use `Models`; supporting resolution, orchestration and queue behavior belongs in feature-local `Services`.

`PlayBack` uses these three folders because each has an existing responsibility. Its root does not contain miscellaneous types or empty use-case scaffolding. Application-wide `Contracts` and `Services` remain reserved for cross-feature concerns. Namespaces follow the folder hierarchy, and each independently meaningful type keeps its own named file.

See [PlayBackQueue.md](PlayBackQueue.md) for the concrete layout. HTTP routing and SignalR hub transport remain in the API host; persisted entities remain in Domain and EF mappings/migrations remain in Infrastructure.

### Runtime components

| Component | Responsibility | Why it's separate |
|---|---|---|
| **Musify.Api** | REST API (users, tracks, playlists), authorizes requests, issues presigned URLs and stream tickets | A thin entry point, it doesn't process media or serve bytes |
| **Domain/Application/Infrastructure** | Domain + use cases + shared infrastructure (EF, S3, MassTransit, ffmpeg) | Logic shared between the API and the Worker |
| **StreamingGateway** | Reverse proxy (YARP) that validates the ticket and serves the audio (`.m4a`) from SeaweedFS | Scales with byte traffic independently of the API, and keeps SeaweedFS private behind it |
| **Worker** | Consumes MassTransit events: transcodes audio to `.m4a` and generates thumbnails | Keeps CPU/IO-heavy work off the HTTP request path |
| **PostgreSQL** *(shared, runs in the separate `SharedServices` repo)* | Metadata (users, tracks, playlists, upload intents) | n/a |
| **RabbitMQ** *(shared, runs in SharedServices)* | Event queue + transactional outbox | Decouples creation from processing |
| **SeaweedFS** *(shared, runs in SharedServices)* | Object storage (S3 + filer) | Stores originals and derivatives (`.m4a` audio, thumbnails) |
| **Zitadel** *(shared, runs in SharedServices)* | Identity (OIDC/OAuth2) | Login and JWT issuance |

## Main flows

### 1. Uploading a track
1. The client requests `POST /tracks/upload-urls`. The API creates **UploadIntents** (reservations) and returns **presigned PUT URLs** (image + audio).
2. The client uploads the files **directly to SeaweedFS** using those URLs (never through the API).
3. The client calls `POST /tracks` with the `intentId`s. The API validates the intents, creates the `Track` (+ `UserHasTrack`), and publishes `CreateTrackResourcesEvent`.
4. The **Worker** consumes the event: moves the originals into place, generates thumbnails, transcodes the audio to `.m4a`, and updates the track's status.

Track owners can edit a track's title and genres with `PUT /tracks/{trackId}`. To replace its picture, the client first requests a picture-only upload URL from `POST /tracks/upload-picture`, uploads the image, and includes its `IntentId` as `NewPictureIntentId` in the update request. The worker copies and processes the new picture through the existing picture workflow. Track audio and other metadata are not editable through this endpoint.

See [MediaProcessing.md](MediaProcessing.md) and [Storage.md](Storage.md) for details.

### 2. PlayBack (streaming)
1. The client requests `GET /tracks/{id}/stream` (authenticated). The API authorizes it and returns `{ manifestUrl, ticket }` (a URL to the `.m4a` plus an RS256 ticket scoped to that track's folder).
2. The player opens the audio URL with `?t=<ticket>` appended (or an `X-Stream-Ticket` header) and downloads it via HTTP range requests.
3. The **StreamingGateway** validates the ticket and forwards the request to the SeaweedFS filer. The bytes flow storage → client.

See [Streaming.md](Streaming.md).

### 3. Authentication
1. The client logs in via OIDC against **Zitadel** and gets an access token (JWT).
2. Musify.Api validates the JWT's signature, issuer and audience.
3. On every validated token, the local user is **synced** (name and picture created or updated). This is just-in-time provisioning.

See [Authentication.md](Authentication.md).

## Data model (entities)

- **User**: `Id` is Zitadel's numeric `sub` (`long`), plus a name and `ProfilePictureUrl`.
- **Track**: original/derivative file names, `AudioFolderName` (the transcoded `.m4a`'s folder), processing state (`ProcessingStatus`), `LifeCycleStatus`.
- **PlayList**: a user's playlist (`UserId`).
- **PlayListHasTrack**: the tracks inside a playlist (with `Position`).
- **UserHasTrack**: ownership, which user owns which track.
- **UploadIntent**: an upload reservation (key, bucket, expected size, status, expiration) used for validation and quota.
- **Upload**: a record of objects uploaded or transferred to storage.

### Playback HTTP and real-time contracts

`Hosts/Musify.Api/DataTransferObjects/PlayBack` owns transport contracts for commands and snapshots, including nested polymorphic payloads. The Host validates requests before mapping them into application commands, and maps application snapshots to response records for REST and SignalR. Application playback models have public mutable state and no JSON annotations. Command receipts use an explicit, versioned canonical binary fingerprint, without JSON metadata, reflection registration or a dependency on HTTP DTOs. See [Playback command fingerprints](PlayBackFingerprints.md) for the byte contract.

### User identifiers at the HTTP boundary

Application responses keep user identifiers as `long`, including playback queue artist identifiers. They do not use JSON ID converters. The API owns user, track and album response DTOs and maps identifiers to invariant decimal strings in `Hosts/Musify.Api/Mappers`; playback uses its own response mapper. The mapping also covers nested search results, paginated collections, listening history and playlist tracks. Pagination and other numeric metadata retain their numeric types. OpenAPI derives string identifier schemas directly from the API DTOs, without a converter schema override. This preserves exact IDs above JavaScript's safe integer limit without changing the response JSON field names.
