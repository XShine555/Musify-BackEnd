# Media processing (Worker + MassTransit)

Transcoding, thumbnails and bucket transfers run in the Worker, not in a request, orchestrated by MassTransit on RabbitMQ.

## Design

- Each workflow has several steps with side effects (download, transform, upload, update the database). A failed step must undo the earlier ones, so each step is a routing-slip activity with its own compensation.
- Outgoing messages use the transactional outbox: they are persisted with the database changes and delivered after commit. Delivery is at least once and the consumer inbox deduplicates by message id within 30 minutes. Storage and filesystem side effects must still be idempotent and compensable.
- Activities do not share the transaction of that outbox. One that must not lose an event when the Worker stops after its save uses `OutboxScope`, which saves the event with the change.
- Creating a track, album or playlist publishes an event through `IEventBus` before saving. A persisted saga initializes its state and starts the routing slip through the consumer outbox, so completion can never overtake initialization. Duplicate creation events are ignored while the saga is processing or failed.
- Production consumers execute routing slips through the consume context, never `IBus.Execute`, which would bypass the scoped outbox.

## Working directory

Activities of one workflow must see the same filesystem at the same absolute path, so run a single worker. Several workers need a shared working filesystem. `RoutingSlipCleanUpConsumer` removes a workflow directory when it completes or faults, and only accepts a GUID-named direct child of the temporary root (never a symbolic link).

## Pictures

`ResizePictureAsWebp` fits the image in the requested box keeping its aspect ratio. `Picture:WebpQuality` (0-100, default 75, `Picture__WebpQuality` in the environment) applies to newly processed pictures only; restart the worker after changing it. A picture with more than `Picture:MaximumPixels` (width by height, 64 million by default) is rejected by its header, before it is decoded: each pixel takes four bytes of memory.

A cover is replaced in the database when the new one is processed, and only then the previous files are deleted. See [storage.md](storage.md).

## Audio

`AudioTranscoderService` runs ffmpeg and produces up to three AAC files in a `transcoded` child directory (configurable codec, bitrates, sample rate and profile, with `+faststart`). Only that directory is uploaded, so the source audio is never uploaded by accident. Each ffmpeg run has its own timeout, and cancellation stops the whole process tree. A missing destination key or an invalid duration faults the workflow instead of reporting success.

ffmpeg reads the source as a file, because m4a files with a trailing index cannot be read from a pipe. The upload is untrusted, so the input is limited to local files (`-protocol_whitelist`) and to the demuxers of the accepted formats (`-format_whitelist`): playlist formats can pull in other files. A new upload format needs its demuxer in that list. `OutputFileName` must match `StreamGateway:AudioFileName`.

| File | Quality | Bitrate (`AudioTranscoder:Ffmpeg`) | Generated when the source is |
| --- | --- | --- | --- |
| `audio.m4a` | Medium (default) | `MediumBitrateKbps`, 128 | Always |
| `audio-low.m4a` | Low | `LowBitrateKbps`, 64 | Over 1.2 x low |
| `audio-high.m4a` | High | `HighBitrateKbps`, 256 | Over 1.2 x medium |

No file is encoded above the source bitrate. The bitrate is read from the audio stream, or from the whole file when the codec does not report it; when neither is known all three are generated. Lossless sources get all three. Codec efficiency is not considered. Tracks processed earlier only have `audio.m4a`.

## Failures

- Receive endpoints retry five times with exponential backoff (1-30 seconds). Argument errors, invalid pictures and missing S3 objects are not retried.
- `ProcessingSlipFaultConsumer` marks unfinished track branches failed and publishes the matching picture or audio failure event. Malformed metadata faults instead of being acknowledged.
- Failed sagas are kept and ignore late events. Failure workflows mark a track as failed before storage cleanup. A playlist or album whose first picture fails stays active without a picture, because nothing else in it depends on the picture.
- Compensation restores the values the activity recorded. An already deleted entity or removed file is a valid outcome.
- S3 cannot join the database transaction, so the names of the files are known before they are written: they are variables of the routing slip. When a slip fails, `ProcessingSlipFaultConsumer` requests the deletion of every file it could have written, also the one of the activity that failed and did not record it. `DeletePicturesConsumer` and `DeleteTrackAudioConsumer` delete only what no row names.
- A compensation that fails ends its slip in the same way as a fault: the resource is marked as failed and its files are deleted.
- Monitor the `_error` queues, routing-slip fault events, failed saga rows and outbox backlog. A business failure can produce a routing-slip fault instead of an `_error` message, so check both. Repair the cause before replaying; never replay a failed creation with a new message id.
- Concurrent picture updates of one entity are correlated by entity id without a version and can finish out of order.

## Rollout note

The Worker no longer has the `download-file-from-url` activity, which no workflow used. RabbitMQ keeps its durable queues, `download-file-from-url_execute` and `download-file-from-url_compensate`, until they are deleted by hand.

The creation sagas replaced three independent create consumers. Deploy with a coordinated rollout: pause submissions, let old workers finish and verify the `create-track`, `create-album` and `create-play-list` queues are empty, remove those obsolete queues, then start the new worker. Never run old and new workers together: the old consumers would start a second slip. No database migration is needed.

## Worker configuration

The Worker needs the same bucket as the API and these sections: `PlayList`, `Album`, `Track`, `MassTransit`, `AudioTranscoder`, `UploadIntent`, `StorageUsage`, `Workers` (temporary directory), `InfrastructureStorage`, `Database`.

## Jobs

They all run in the Worker and are registered in `AddJobs`. There are two kinds.

`PeriodicJob` runs at the start and then once per configured interval, in every Worker instance:

- `UploadIntentExpirationJob` expires issued intents and deletes expired rows past retention with conditional SQL, so it never overwrites an intent consumed at the same time.
- `TemporaryUploadsCleanupJob` removes old temporary uploads.

Without them stale intents are never cleaned up.

- `StorageUsageJob` measures the bucket per category (audio, images, metadata) and stores a snapshot for the administration area. It needs the `StorageUsage` and `Album` configuration sections, see [storage.md](storage.md).

`DailyJobRunner` runs an `IDailyJob` at a fixed UTC time:

| Job | Time (UTC) | Work |
| --- | --- | --- |
| `DailyMixGenerationJob` | 00:00 | Generates the mixes of every user who has listened to something. |
| `ListeningHistoryCleanupJob` | 03:00 | Deletes old listens that did not count. |
| `PlayBackReceiptCleanupJob` | 04:00 | Deletes playback command receipts past `Workers:PlayBackReceiptRetentionDays`. |
| `PlayBackDeviceCleanupJob` | 04:15 | Deletes devices not seen for `Workers:PlayBackDeviceRetentionDays`. |

- `DailyJobRuns` stores the scheduled time of the last completed run of each job. Its row stays locked during the run, so with several Workers only one runs the job.
- A run missed while the Worker was down is done when it starts, once, however many days were missed.
- A run that fails, or that a crash interrupts, is not recorded. It is tried again every 15 minutes, or at the next start.
