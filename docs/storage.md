# Storage (SeaweedFS / S3)

SeaweedFS holds the uploaded originals and their derivatives, through its S3 API (`AWSSDK.S3`, `IStorageService`) and its filer HTTP, which the gateway uses. The API and the worker use the same bucket (`ApplicationStorage:Bucket`).

## Key layout

- `temporal/{userId}/...`: temporary uploads, the target of presigned PUTs before an intent is consumed. `UploadIntent:TemporalRootPrefix` sets the prefix; the cleanup job only looks at the current one, so changing it leaves the objects of the previous prefix behind.
- `uploads/{userId}/...`: originals already consumed. The user is the owner of the resource when the file was uploaded, and an ownership transfer does not move it. The row stores the whole key (`OriginalPictureKey`, `OriginalAudioKey`) so the file can be deleted later.
- `Tracks/...`: generated thumbnails and transcoded audio (`audio.m4a`, AAC with faststart).

Keys are always built with `StorageKey.Combine`. In the filer, objects live under `/buckets/{bucket}/{key}`, so the gateway rewrites `/media/{key}` to that path.

## Usage measurement

`StorageUsageJob` (Worker) measures the bucket periodically and stores the result in `StorageUsageSnapshots`; the API only reads the latest row (`GET /admin/storage`). It lists these roots with `ListObjectsAsync`: the track, playlist and album parent folders (`Tracks`, `PlayLists`, `Albums` by default) and the uploads folder (`uploads`). Each object is counted once, by its key:

- Audio: any key with a segment equal to `Track:Routes:OriginalAudiosFolder` or `Track:Routes:ProcessedAudioFolder`. This includes the consumed originals under `uploads/{userId}/Tracks/OriginalAudios` and everything under `Tracks/ProcessedAudios`.
- Images: keys with an image extension (`.webp`, `.jpg`, `.jpeg`, `.png`, `.gif`, `.avif`) that are not audio.
- Metadata: any other object under those roots.

`temporal/...` is excluded because it is transient. Configuration is in the `StorageUsage` section, see [administration.md](administration.md). The job lists the whole bucket content, so keep the interval long (hourly by default).

## Deleting files

Files are deleted by the worker, only after the database change that stops using them is committed:

- Deleting a track or playlist marks it `Removing` and publishes `DeleteTrackEvent` or `DeletePlayListEvent`; a routing slip deletes its files and then the row.
- Deleting an album removes the row and publishes `DeletePicturesEvent` with its four pictures.
- A processed cover change publishes `DeletePicturesEvent` with the pictures it replaced, in the same save. Simultaneous changes of one resource wait for each other, so each one deletes the pictures of the one before.
- A cover change that fails publishes `DeletePicturesEvent` with its own original and the sizes it could have uploaded. A failed transcoding publishes `DeleteTrackAudioEvent` with its folder.

`DeletePicturesConsumer` keeps the default pictures and every file that a row of the same kind still names, so repeating the event is safe. `DeleteTrackAudioConsumer` does the same with the folders. Rows from before the key was stored have it empty: the original is then deleted from the folder of the current owner and from the one of the user whose upload intent has that object name.

## Presigned URLs

The client talks to S3 directly with short-lived signed URLs, so large files never pass through the API:

- Uploads are presigned PUTs with a signed `Content-Type` and `If-None-Match: *`.
- Images are presigned GETs.

## Upload intents and quota

Each upload-urls call creates intents (reservations) that are consumed when the track, playlist or album is created. `UploadIntentIssuer` issues them for every kind of file, and `UploadProcessingStarter` consumes them and publishes the event that starts the processing. The signed URL is short (`UploadIntent:UploadUrlExpiresInSeconds`, 120 by default) because it only has to be valid when the upload starts; the intent lasts longer (`UploadIntent:UploadIntentExpiresInSeconds`, 1800) so a slow upload can still be used. File types are a closed list (`UploadRules`). An uploaded audio may have up to `UploadIntent:MaxUploadBytes` (100 MiB) and a picture up to `UploadIntent:MaxPictureUploadBytes` (10 MiB); it is checked when the intent is used. A per-user quota limits the size and number of intents issued while their URL is valid. `UploadIntentExpirationJob` (in the worker) marks old intents as expired and later deletes them.

## What is public

- Public: the S3 API behind TLS (presigned URLs need it) and the streaming gateway.
- Never public: the filer, master, volume server and admin UI.
- In production `InfrastructureStorage:Address` must be the public S3 endpoint, because the signature is computed for that host. If the servers cannot reach it internally, sign with the public host and run server-side operations against an internal one.
