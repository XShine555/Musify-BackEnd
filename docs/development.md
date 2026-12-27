# Development

Compose and environment setup belong to the Deploy repository; see its README. From Deploy, `musify up` starts VPS Services and the whole stack in Docker (local, LAN or tunnel); the steps below run the applications from the IDE instead.

## Startup

1. Start VPS Services (Postgres, Zitadel, SeaweedFS, RabbitMQ, Jaeger).
2. From Deploy, run its bootstrap jobs (stream-ticket keys, migrations, bucket, Zitadel apps):

```sh
docker compose -f ../Deploy/compose.yml -f ../Deploy/compose/overlays/development.yml up -d
```

3. Run the applications:

```powershell
dotnet run --project Hosts/Musify.Api               # :5111, /scalar/v1, /openapi/v1.json
dotnet run --project Hosts/Musify.StreamingGateway  # :8081, /health, /media/...
dotnet run --project Hosts/Musify.Worker            # background
npm --prefix ../WebApp run dev                      # :5174
```

To run the API from the IDE, put the `Authentication` values that `zitadel-init` wrote to `../Deploy/.env` into user-secrets. Database, bucket and credentials come from `../Deploy/.env`.

## Music pagination

`GET /tracks/users/{userId}` lists tracks created by that user. It accepts the optional query parameters `search`,
`genre` and `audioStatus`. `search` matches the title and artist without case sensitivity. The existing `name`
parameter searches the title. Genre and audio status use the existing enum values. `genre` works as in `GET /tracks`:
case does not matter, an empty value is no filter and an unknown one answers 400.
The API applies all filters before calculating the total and orders the results by creation date, then track ID.
Request successive pages using `pageNumber` and stop when the response's `hasNextPage` is false.

Playlist responses include `trackCount`. It counts the active tracks included in the playlist tracks endpoint.

## Migrations

The `migrate` job applies them on every `up`. By hand:

```powershell
dotnet ef database update --project Core/Musify.Infrastructure --startup-project Core/Musify.Infrastructure --context Database
```

The connection string comes from user-secrets or `Database__ConnectionString`.

`ExpandGenreCatalog` adds the classifier's styles to the PostgreSQL `genre` enum. Apply the migration before deploying the API and Worker that use the expanded catalog. Regenerate and update client-side genre validation before switching clients to the expanded API. To roll back, first retag any tracks that use the new values. PostgreSQL rejects the rollback if any of those values remain in use.

`AddOriginalFileKeys` only adds empty columns. `AddUniqueUserTrack` deletes repeated library entries. `KeepResourcesWithoutTheirFailedPicture` makes active the playlists and albums whose first picture failed and clears the names of the pictures that were never processed. Apply them before deploying the new version, and start the new Worker before the new API: RabbitMQ drops `DeletePicturesEvent` while no worker has its queue.

### Upgrades that stop every service

The deployment stops the API, the Worker and the gateway before it applies the migrations, so no instance of the previous version runs against the new schema. That is why the migrations below remove tables and columns in one step. If two versions ever have to run at the same time, first release the code that no longer uses them and drop them in the next release.

- `DropUpload` removes the `Upload` table, a log of the files that the Worker stored. Nothing read it.
- `DropUnusedAudioAndQueueColumns` removes `DownloadRequested`, `RetryCount` and `LastRetryAt` of `Tracks`, and `IsPriority` of `PlayBackQueueEntries`, which `Section` replaced. The API still answers `isPriority`, computed from the section.
- `IndexListeningHistory` replaces the two simple indexes of `ListeningHistory`. PostgreSQL blocks writes to the table while it builds them, which only takes long with millions of rows.
- `AddMixKind` stores the kind of every existing mix, derived from its title.
- `AddDailyJobRuns` and `DropHangfire` replace Hangfire. The second one drops its tables if they exist, and its schema if nothing else is in it. The first start after the upgrade runs the four daily jobs once, because no run is recorded yet.

`Down` creates what was removed again, without its old rows.

## Stream tickets

The API signs with the private key and the gateway verifies with the public one. `keys-init` generates both in `../Deploy/keys/`. Configure `StreamTicket:PrivateKeyPath` (API) and `StreamTicket:PublicKeyPath` (gateway).

## Tests

```sh
dotnet test BackEnd.slnx
```

- `Application.Tests` use in-memory SQLite instead of mocks, because handlers build real LINQ on `IDatabase`. Plain interfaces (`IStorageService`, `IEventBus`) are mocked.
- `Infrastructure.Tests` and `Api.Tests` use Testcontainers (real Postgres, and SeaweedFS for storage) and need Docker running. `Api.Tests` replaces network services with fakes and the JWT scheme with a header-based test handler.
- `Musify.Worker` has no test project: the logic it runs lives in Infrastructure and is tested there.

## Configuration

`appsettings.json` is the template, `appsettings.Development.json` holds development values, and in Docker everything is overridden with `Section__Key` environment variables. In the sections registered with `AddValidatedOptions`, a key that no class reads stops the start instead of being ignored. When a key is removed from a class, remove it from Deploy in the same release.

## Requirements

.NET 11 SDK, Node 22, Docker, and ffmpeg on the PATH (for the Worker).
