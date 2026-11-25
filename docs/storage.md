# Storage (SeaweedFS / S3)

SeaweedFS holds the uploaded originals and their derivatives, through its S3 API (`AWSSDK.S3`, `IStorageService`) and its filer HTTP, which the gateway uses. The API and the worker use the same bucket (`ApplicationStorage:Bucket`).

## Key layout

- `temp/{userId}/...`: temporary uploads, the target of presigned PUTs before an intent is consumed.
- `uploads/{userId}/...`: originals already consumed.
- `Tracks/...`: generated thumbnails and transcoded audio (`audio.m4a`, AAC with faststart).

Keys are always built with `StorageKey.Combine`. In the filer, objects live under `/buckets/{bucket}/{key}`, so the gateway rewrites `/media/{key}` to that path.

## Usage measurement

`StorageUsageJob` (Worker) measures the bucket periodically and stores the result in `StorageUsageSnapshots`; the API only reads the latest row (`GET /admin/storage`). It lists these roots with `ListObjectsAsync`: the track, playlist and album parent folders (`Tracks`, `PlayLists`, `Albums` by default) and the uploads folder (`uploads`). Each object is counted once, by its key:

- Audio: any key with a segment equal to `Track:Routes:OriginalAudiosFolder` or `Track:Routes:ProcessedAudioFolder`. This includes the consumed originals under `uploads/{userId}/Tracks/OriginalAudios` and everything under `Tracks/ProcessedAudios`.
- Images: keys with an image extension (`.webp`, `.jpg`, `.jpeg`, `.png`, `.gif`, `.avif`) that are not audio.
- Metadata: any other object under those roots.

`temp/...` is excluded because it is transient. Configuration is in the `StorageUsage` section, see [administration.md](administration.md). The job lists the whole bucket content, so keep the interval long (hourly by default).

## Presigned URLs

The client talks to S3 directly with short-lived signed URLs, so large files never pass through the API:

- Uploads are presigned PUTs with a signed `Content-Type` and `If-None-Match: *`.
- Images are presigned GETs.

## Upload intents and quota

Each upload-urls call creates intents (reservations) that are consumed when the track or playlist is created. A per-user quota limits active intents and sizes. `UploadIntentExpirationJob` (in the worker) expires old intents and frees quota; if it is not running, stale intents block new uploads.

## What is public

- Public: the S3 API behind TLS (presigned URLs need it) and the streaming gateway.
- Never public: the filer, master, volume server and admin UI.
- In production `InfrastructureStorage:Address` must be the public S3 endpoint, because the signature is computed for that host. If the servers cannot reach it internally, sign with the public host and run server-side operations against an internal one.
