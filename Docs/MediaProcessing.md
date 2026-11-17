# Media processing (Worker + MassTransit)

Heavy processing (audio transcoding, thumbnails, bucket transfers) happens **outside the HTTP request**, in the **Worker**, orchestrated with **MassTransit** on top of RabbitMQ.

## Why async, and why routing slips

- Transcoding audio and resizing images is CPU/IO-intensive: it shouldn't block an API call.
- It's a **multi-step process with side effects** (download from S3 → transcode → upload results → update the DB). If a step fails, the previous ones need to be **undone**. That's what **routing slips** are for (MassTransit's Saga pattern): each step is an *activity* with its own **compensation**.
- **Transactional outbox** (EF + MassTransit): outgoing messages are persisted with the scoped database changes and delivered after commit. Delivery is at least once; the consumer inbox deduplicates the same message ID within its configured 30-minute window. S3 and local filesystem side effects still need idempotent operations and compensation.

## Trigger

When a track, album or playlist is created, its handler publishes a creation event through `IEventBus` before saving the shared scoped database. The persisted processing saga initializes its state and starts the source routing slip through the consumer outbox. This prevents processing completion or failure from overtaking saga initialization. Duplicate creation events are ignored while the saga is processing or failed.

Picture replacement and deletion consumers build routing slips and execute them using the consume context's send/publish providers and cancellation token. Direct `IBus.Execute` is deliberately avoided in production consumers because it bypasses the scoped outbox. The application interface remains independent of MassTransit.

## Routing slip builders

- `CreateTrackRoutingSlipBuilder`: creating a track (consumes intents, moves files, kicks off processing).
- `PictureWorkflowRoutingSlipBuilder`: image pipeline (download → resize → upload → update).
- `AudioWorkflowRoutingSlipBuilder`: audio pipeline (download → transcode to `.m4a` → upload folder → update).
- `DeleteTrackRoutingSlipBuilder`, `DeletePlayListRoutingSlipBuilder`, `PlayListPictureSourceRoutingSlipBuilder`, `AlbumPictureSourceRoutingSlipBuilder`, `TrackPictureSourceRoutingSlipBuilder`.

`RoutingSlipBuilderFactory` supplies common correlation and cleanup subscriptions, plus subject/workflow metadata for processing faults. Existing workflow kind strings remain unchanged; `TrackSource` identifies failures before the picture/audio split. Missing correlation is omitted instead of represented by an empty GUID.

## Activities (steps)

Grouped by area:
- **Files**: `DownloadFileFromBucketActivity`, `UploadFileToBucketActivity`, `TransferFilesToBucketActivity`, `CopyFileInBucketActivity`, `RemoveFileFromBucketActivity`.
- **Audio**: `GenerateAudioWorkflowPathsActivity`, `TranscodeAudioActivity` (ffmpeg → `.m4a`), `ChangeTrackAudioActivity` (saves `AudioFolderName` and marks it `Completed`).
- **Pictures**: `GeneratePictureWorkflowPathsActivity`, `ResizePictureActivity` (SkiaSharp), `ChangeTrackPictureActivity`, `ChangePlayListPictureActivity`, `ChangeAlbumPictureActivity`. Database update activities return compensation logs containing the previous values.
- **Tracks/Playlists**: `MarkTrackAsRemovingActivity`, `DeleteTrackFromDbActivity`, `PublishTrackProcessingEventsActivity`, and their playlist equivalents.
- **UploadIntents**: `ConsumeUploadIntentsActivity`.

`RoutingSlipCleanUpConsumer` reacts to `Completed`/`Faulted` to remove the workflow directory. It accepts only a GUID-named immediate child of the configured temporary root and rejects a symbolic link/junction as the cleanup target. Repeated cleanup of an absent directory succeeds. Relative configured roots are normalized once during options initialization; blank roots are rejected.

All activity endpoints for a workflow must see the same filesystem at the same absolute path. The current worker deployment runs one worker. Multiple worker instances require a shared working filesystem or a separate redesign of local-file activities; do not scale these queues across isolated local disks.

## Picture resizing

`IPictureService.ResizePictureAsWebp` runs Skia's synchronous decode, resize, and WebP encode directly in the worker activity. It does not schedule another thread-pool task. `ResizePictureActivity` remains asynchronous for copying the result to disk. Worker endpoint concurrency controls parallel processing.

The service fits the picture inside the requested box while preserving its aspect ratio. `Picture:WebpQuality` controls encoding quality from 0 through 100 and defaults to 75. Override it with the worker environment variable `Picture__WebpQuality`; invalid values fail startup validation. Restart the worker after changing this setting. It affects newly processed pictures; existing images are not regenerated.

The service leaves the input stream open and returns an owned output stream positioned at zero; the caller disposes both streams. Cancellation is checked between native stages and after encoding, but cannot interrupt an individual Skia call. Failed or canceled encoding disposes the output buffer, and expected cancellation is not logged as an image-processing error.

## Audio transcoding

`AudioTranscoderService` calls **ffmpeg**, reading the original from stdin and producing a single `audio.m4a` in a `transcoded` child directory: AAC with a configurable codec/bitrate/sample-rate/profile, and `-movflags +faststart`. The input stays available until workflow cleanup so an activity replay can read it again. Only the output directory is transferred, avoiding an accidental upload of the source audio. Duration retains fractional seconds.

One timeout covers stdin copying, output draining and process execution. Cancellation or an input-copy failure stops the process tree; cleanup waits are bounded. `TransferFilesToBucketActivity` uploads to `Tracks/ProcessedAudios/{folder}/`, and `ChangeTrackAudioActivity` saves the destination folder and marks it completed. Empty destination keys and invalid/missing durations fault the workflow instead of publishing success. Track deletion removes the processed folder, including its audio object.

## Failure handling and operations

- Receive endpoints use five bounded exponential retries (1–30 second intervals) for retryable failures. Argument errors and missing S3 objects do not retry. Retry duration also includes the underlying client's network/retry timeouts.
- Processing slips, including original source-copy slips, notify `ProcessingSlipFaultConsumer`. It validates dynamic workflow metadata, marks unfinished track branches failed and publishes the matching picture/audio failure event, including albums. Malformed metadata faults rather than being silently acknowledged.
- Creation sagas retain failed state and ignore late completion/failure/duplicate-start events. Success finalizes and removes the saga. Failure workflows mark the entity failed before storage cleanup, so storage outages cannot postpone the lifecycle update indefinitely.
- Compensation restores the values recorded by the completed activity. Optional prior track processing statuses in new logs are additive; older logs retain their former failure-status behavior. Already deleted entities and already removed local files are valid compensation outcomes. Upload-intent compensation only reverts intents changed by that activity and respects expiration.
- Partial folder transfers attempt bounded cleanup of attempted object keys before propagating the original failure. A process crash or failed cleanup can still leave orphaned objects; database transactions cannot atomically commit S3 operations.
- Monitor endpoint `_error` queues, routing-slip fault/compensation-failure events, failed saga rows, and outbox backlog. An activity's exhausted business failure can produce a routing-slip fault instead of an `_error` message. Inspect both paths. Repair the cause before replaying; do not blindly replay a failed creation with a fresh message ID.
- The API and Worker register the existing OpenTelemetry instrumentation, including MassTransit traces and metrics. The Worker now uses its already present OpenTelemetry section and shared deployment exporter setting; no new configuration key or production package was introduced.

Distinct concurrent picture updates are still correlated by entity ID, without an operation version. They can finish out of order. Versioned operation/completion contracts and failed-saga retention are follow-up work; the inbox is not a substitute for those guarantees.

## Worker rollout compatibility

Existing message fields, saga schema and existing workflow-kind strings are preserved. The `Update*` picture/audio events, consumers, activities and their endpoint names were renamed to `Change*` (for example `update-track-picture` is now `change-track-picture`), so queues and the outbox must be drained before deploying (see the deployment note in `Architecture.md`). `RemoveFileFromBucketArguments.IsFolder` defaults to `false` for old messages; new deletion slips explicitly set it for processed audio. Compensation logs add optional prior-status fields.

Creation dispatch moved from three independent consumers into their existing sagas. Use a coordinated worker rollout:

1. Pause new create/update/delete submissions and allow old workers to finish outstanding workflows, saga events and outbox delivery.
2. Verify `create-track`, `create-album` and `create-play-list` queues are empty, including unacknowledged deliveries. Stop all old workers.
3. Remove those three obsolete, drained consumer queues/bindings through broker administration; otherwise they continue accumulating published creation events without a consumer. Preserve the saga queues and activity queues.
4. Start the new worker version, verify processing and outbox delivery, then resume submissions.

Avoid overlapping old/new worker versions: old create consumers would launch an additional slip alongside saga-owned dispatch. No database migration is required. This document describes rollout requirements; no running deployment or broker topology has been changed by the refactoring.

## What the Worker needs configured

The Worker registers: storage (S3), transcoder (ffmpeg), pictures, the DB, the MassTransit consumers, and the upload-intent jobs. Its `appsettings` needs the right sections: `Bucket` (= `webapi-storage`, same as the API), `PlayList`, `Track`, `MassTransit`, `AudioTranscoder`, `UploadIntent`, `Workers` (temp directory), `InfrastructureStorage`, `Database`.

## Background jobs

- `UploadIntentExpirationJob`: atomically expires eligible issued intents and deletes expired rows past retention, using conditional SQL updates/deletes. It does not load and later overwrite a concurrently consumed intent.
- `TemporalUploadsCleanUpJob`: cleans up old temporary uploads.

Both run on the Worker host (`AddUploadIntentJobs`). If they aren't registered anywhere, stale intents never get cleaned up on their own.
