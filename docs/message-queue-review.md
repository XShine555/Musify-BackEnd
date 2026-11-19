# Message queue review and refactoring plan

Investigation completed before implementation on 2026-11-09. Scope: backend message delivery, Courier workflows, persisted processing state, and the storage/process/job dependencies they invoke. The playback playlist algorithm is outside this scope; its event publisher and SignalR consumer were inspected. A pre-existing user diff in `PlayBackService.cs` is preserved.

## Current architecture and execution flow

The API validates upload intents against EF and S3, changes domain entities, publishes through the application `IEventBus`, then saves the scoped `Database`. `MassTransitEventBus` adapts `IPublishEndpoint`; the EF bus outbox persists these messages with application changes. RabbitMQ distributes create events independently to a resource consumer and a persisted state-machine saga. Resource consumers build Courier slips: copy originals to final keys, consume upload intents, then publish picture/audio processing events. Picture slips generate a local directory, download, resize/upload three variants, update EF, and publish completion. Audio slips generate a directory and mark processing, download, run ffmpeg, upload the directory, update EF, and publish completion. Courier compensates previously completed activities after a failure. Fault subscriptions publish domain failure events; sagas aggregate track branches and initiate cleanup/failure marking. Completion/fault subscriptions remove local directories. Delete slips mark removing, delete storage objects, then delete EF rows. MassTransit owns delivery acknowledgement, bounded endpoint retries, inbox deduplication, outbox delivery and shutdown.

The worker also runs upload-intent expiration and temporary-object cleanup hosted services and Hangfire daily-mix/history jobs. Playback updates use the same bus outbox to notify each API instance, whose consumer forwards the version through SignalR. No custom serializer is registered: MassTransit owns JSON serialization. Message records and Courier arguments/logs are wire contracts, including contracts for already queued slips.

## File and responsibility inventory

All paths below are relative to `BackEnd/`. The companion inventory at the end enumerates individual files, including unchanged contracts.

| Paths | Responsibility |
| --- | --- |
| `Hosts/Musify.Api/Extensions/ServiceCollectionExtensions.cs`, `Program.cs` | API composition, bus client, playback consumer |
| `Hosts/Musify.Worker/Program.cs`, `appsettings*.json` | Worker composition/configuration, Hangfire scheduling |
| `Core/Musify.Infrastructure/MassTransit/DependencyInjection/*.cs` | Validated options, RabbitMQ, inbox/outbox, retries, saga repositories, activities and builders |
| `Core/Musify.Infrastructure/Configuration/{MassTransit,Worker,Audio}Configuration.cs` | Transport, workspace and ffmpeg settings |
| `Core/Musify.Application/Contracts/{IEventBus,IDatabase,IDatabaseTransaction,IStorageService,IAudioTranscoderService,IPictureService}.cs` | Inward dependency boundaries; these interfaces are justified |
| `Core/Musify.Application/Events/*.cs` | Create/update/delete, processed/failed, playback wire records |
| `Core/Musify.Application/{Tracks,Albums,PlayLists}/{Create*,Update*,Delete*,Request*}.cs`, `Services/UploadIntentValidator.cs` | Message producers, ownership/input validation and EF changes |
| `Core/Musify.Infrastructure/MassTransit/Consumers/*.cs` | Routing-slip launches, fault translation, local cleanup |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/*.cs` | Ordered workflow construction and event subscriptions |
| `Core/Musify.Infrastructure/MassTransit/{Arguments,Logs}/*.cs` | Activity input and compensation contracts |
| `Core/Musify.Infrastructure/MassTransit/Activities/**/*.cs` | Storage, local files, transcoding, EF state, publishing and compensation |
| `Core/Musify.Infrastructure/MassTransit/Sagas/*.cs` | Persisted creation workflows and aggregate branch completion/failure |
| `Core/Musify.Infrastructure/Persistence/{Database,DatabaseDependencyInjection,AuditableEntityInterceptor}.cs`, `Persistence/Migrations/*` | Same scoped EF context, outbox/inbox/saga mappings and existing schema |
| `Core/Musify.Domain/Entities/{Track,Album,PlayList,UploadIntent,Upload}.cs`, `ValueObjects/{TrackAudio,TrackPictures,AlbumPictures,PlayListPictures,ProcessingStatus,UploadIntentStatus,LifeCycleStatus}.cs` | Persisted processing data and meaningful optional state |
| `Core/Musify.Infrastructure/Services/{StorageService,AudioTranscoderService,PictureService,ServicesDependencyInjection}.cs` | External side effects and registration |
| `Core/Musify.Infrastructure/Jobs/*.cs` | Expiration, cleanup and scheduled application commands |
| `Core/Musify.Infrastructure/Observability/OpenTelemetryDependencyInjection.cs`, `Hosts/Musify.Api/PlayBack/PlayBackChangedConsumer.cs`, `Core/Musify.Application/PlayBack/Services/PlayBackService.cs` | Tracing/metrics and playback notification path |
| `Tests/Musify.{Application,Infrastructure,Api}.Tests/**`, `Directory.*`, `Musify.slnx` | Existing verification and dependencies |

## Findings and issue tracking

Status starts Pending unless explicitly deferred. No issue is Resolved until implemented and verified. Priorities describe impact, not implementation order alone.

| ID / category | Priority / impact | File and section | Problem and technical consequence | Resolution / expected outcome | Status |
| --- | --- | --- | --- | --- | --- |
| Q01 correctness | Critical / correctness, reliability | `MassTransit/Consumers/*Consumer.cs`, `Consume` launching slips | `IBus.Execute` bypasses scoped consumer outbox and cancellation; retry can launch a second slip before inbox commit | Execute using consume-context send/publish providers and its token; launch and inbox success coordinate | Resolved |
| Q02 correctness | High / correctness | `Activities/Pictures/Update{Track,Album,PlayList}PictureActivity.cs`, `Execute` | Builds a compensation log, then returns `Completed()` without it; compensation is unreachable | Return `Completed(log)`; test restoration and missing-entity idempotency | Resolved |
| Q03 correctness/type safety | High / correctness, maintainability | `Consumers/ProcessingSlipFaultConsumer.cs`, `RoutingSlip/RoutingSlipVariableNames.cs` | Album branch omitted; malformed/unknown metadata silently acknowledged; string closed set allows omissions | Typed workflow enum with existing string wire values; explicit validation and album branch | Resolved |
| Q04 correctness | High / correctness | Source builders (`CreateTrack`, `AlbumPictureSource`, `PlayListPictureSource`, `TrackPictureSource`) | No fault subscription/subject metadata; failed copy or intent consumption strands creation sagas | Add appropriate branch metadata and failure subscriptions without altering event records | Resolved |
| Q05 correctness/architecture | High / correctness | `Sagas/*StateMachine.cs`, `Consumers/Create{Track,Album,PlayList}Consumer.cs` | Create event fans out independently to saga and launcher; fast terminal events may arrive before saga insertion and be discarded | Start creation slip in initial saga behavior through its outbox; remove redundant create launch consumers; ignore duplicate starts in active/failed states. Requires draining old create-consumer queues during rollout | Resolved |
| Q06 correctness | High / reliability | `Activities/Audio/UpdateTrackAudioActivity.cs`, `Execute` | Empty folder publishes success without updating audio; nested catches try to persist failed state in an already failing/cancelled transaction | Reject invalid folder at boundary; direct success path; persist terminal failure through workflow fault handling | Resolved |
| Q07 complexity | Medium / readability, maintainability | `Activities/Audio/{GenerateAudioWorkflowPaths,TranscodeAudio,UpdateTrackAudio}Activity.cs`; activity Execute catches generally | Repeated catch/log/rethrow and nested failure writes obscure ownership; transcode activity loads EF solely for failure bookkeeping | Let MassTransit report Execute failures, centralize terminal status handling; retain meaningful compensation handling | Resolved |
| Q08 correctness | High / correctness | `Consumers/*ProcessingFailedConsumer.cs`, `Activities/Tracks/MarkTrackAsFailedActivity.cs` | Marks failure only after storage deletion; outage strands lifecycle; pending/processing track flags remain in-progress indefinitely | Mark failed before cleanup; mark unfinished media branches failed, retaining completed data | Resolved |
| Q09 resources/correctness | High / reliability | `Services/AudioTranscoderService.cs`, process input/wait | Cancellation does not kill ffmpeg; timeout starts after stdin copy; copy failure can leave subprocess running | One timeout/cancellation lifetime covering input/output/wait; kill process tree and await exit on failure; test fake process cancellation | Resolved |
| Q10 correctness | High / correctness | `RoutingSlip/Builders/DeleteTrackRoutingSlipBuilder.cs` | Processed audio folder key passed to single-object delete; audio.m4a survives track deletion | Preserve existing activity/argument wire contract; add explicit folder-removal flag defaulting false and use `RemoveFolderAsync` | Resolved |
| Q11 duplication/nullability | Medium / readability, maintainability | All routing builders, correlation variable initialization | Eight repetitions convert absent correlation to fake `Guid.Empty`; no reader uses variable | Small cohesive slip factory handles tracking/correlation and common subscriptions; omit absent correlation rather than fabricate it | Resolved |
| Q12 resources/security | High / reliability | `Consumers/RoutingSlipCleanUpConsumer.cs`, recursive delete | Uses message-supplied path without confinement, warns on normal repeated cleanup, duplicate catch/log/rethrow | Validate immediate workflow directory beneath configured root; missing directory is successful idempotency; propagate real errors | Resolved |
| Q13 correctness | Medium / correctness | `Activities/UploadIntents/ConsumeUploadIntentsActivity.cs` | Missing intents silently accepted; compensation unconditionally resurrects every requested intent as Issued | Validate full distinct input set; consume only valid lifecycle states; log/revert only intents actually changed, only while still Consumed | Resolved |
| Q14 simplicity/performance | Medium / maintainability, performance | Picture update activities; `DeletePlayListRoutingSlipBuilder.cs`; `Activities/Files/UploadFileToBucketActivity.cs` | EF `Update` on already tracked rows marks unrelated fields; type patterns obscure nullable legacy-column checks; LINQ for two path segments | Use change tracking; explicit checks for legacy nullable EF picture columns; reuse established `StorageKey.Combine` | Resolved |
| Q15 resources | Medium / reliability | `Services/StorageService.cs`, `TransferFilesAsync` | Undisposed transfer helper, misspelling, duplicate path combination/counters; partial uploads have no compensation log on failure | Reuse single-file upload path, deterministic keys, cleanup acknowledged partial uploads on failure using bounded cleanup token; propagate original failure | Resolved |
| Q16 cleanup/organization | Low / maintainability | Unreferenced `Logs/GeneratePictureWorkflowPathsLog.cs`; registered but unused URL download activity/contracts | Dead helper and unused network workflow increase supported surface | Remove unreferenced log; retain existing URL activity wire endpoint for queued-message compatibility (no speculative endpoint removal) | Resolved |
| Q17 jobs/cancellation | Medium / correctness | `Jobs/TemporalUploadsCleanupJob.cs`, deletion catch; upload expiration job filter | Per-object catch swallows cancellation and continues logging; pattern syntax/inline branches conflict with requested style | Propagate cancellation; explicit cancellation filters and expanded control flow | Resolved |
| Q18 tests | High / maintainability | `Tests/Musify.Infrastructure.Tests`, absent messaging coverage | No routing-slip, failure mapping, compensation or saga tests; mocks of event bus miss transactional bugs | Add focused in-memory MassTransit workflow/saga tests plus activity tests with real relational test data; run all existing projects | Resolved |
| Q19 docs/observability | Medium / operability | `docs/media-processing.md`; worker composition | Claims outbox means never duplicated; worker does not register existing telemetry | Correct delivery guarantees and document retry/error/compensation operations. Enable existing observability registration in Worker after confirming its settings already exist in both appsettings files and the shared deployment environment | Resolved |
| Q20 concurrency | High / correctness | Resource update contracts; saga correlation by entity ID; storage side effects | Two distinct picture updates can complete out of order; database outbox cannot atomically undo S3; deduplication is finite | Deferred: operation IDs/versioned completion and conditional updates require coordinated wire/persistence/API design. Document limitation; do not pretend inbox provides global exactly-once side effects | Deferred: contract/schema scope |
| Q21 persistence cleanup | Low / maintainability | `TrackAudio.cs`, database mappings; failed saga rows | Unused legacy retry/download columns and failed saga retention | Deferred: destructive schema cleanup and operational retention policy need rollout decisions; retaining compatible columns is safer than a gratuitous migration | Deferred: migration/retention policy |
| Q22 dependency risk | High / reliability/security | `Directory.Packages.props`, ImageSharp 2.1.13 | Restore reports existing high/moderate vulnerability advisories; untrusted uploads exercise this dependency | Deferred: image-library major-version migration is separate from queue refactoring; record actual restore warnings and recommend dedicated upgrade verification | Deferred: dependency migration |
| Q23 configuration | Medium / maintainability | `Configuration/WorkerConfiguration.cs` | Nested routes default can bypass child validation; root is used for filesystem side effects | Reject blank roots and normalize relative roots once at startup, preserving existing development configuration; split WorkerRoutes into its named file | Resolved |

### Additional findings from implementation and final review

| ID / category | Priority / impact | File and section | Problem and technical consequence | Resolution / expected outcome | Status |
| --- | --- | --- | --- | --- | --- |
| Q24 replay correctness | High / correctness, resources | `Activities/Audio/TranscodeAudioActivity.cs`; path-generation activities | Transcode deletes input before acknowledgement; GUID workspace generation changes on retries. Keeping the input without separating outputs would upload it as processed audio | Keep input until terminal cleanup, isolate `transcoded` output, derive directories/picture names from slip tracking number; audio workflow tests inspect output contents | Resolved |
| Q25 organization | Low / readability | `Services/AudioTranscoderService.cs`, service DI; `Consumers/EndpointHelper.cs` | Class was named AudioService despite filename; routing endpoint helper lived under Consumers while builders depended on it | Rename class/DI to AudioTranscoderService and move endpoint helper into RoutingSlip, without changing queue names | Resolved |
| Q26 compensation correctness | High / correctness | Track audio/picture compensation logs and activities | Always marking restored data Failed hides a previously completed resource | Capture and restore prior status, with optional additive log fields whose defaults preserve old-message behavior | Resolved |
| Q27 duplication | Low / maintainability | `MassTransitDependencyInjection.Options.cs` | Private options helper duplicates the existing Application configuration helper | Reuse existing AddValidatedOptions and remove duplicate partial file | Resolved |
| Q28 deployment constraint | High / architecture, reliability | Local-file Courier activities and worker deployment | Workflow activities assume access to one filesystem; separate worker disks cannot exchange file paths | Document the existing single-worker/shared-filesystem constraint; no speculative distributed storage redesign | Not applicable: current single worker; scaling redesign deferred |
| Q29 retry classification | Medium / performance, operability | `MassTransitDependencyInjection.cs`, retry policy; `StorageService.CopyFileAsync` | Real-broker test demonstrated repeated copy attempts for a permanently missing object; duplicated per-attempt error logs | Exclude argument errors and S3 missing keys from retry, retain five transient retries; remove duplicate copy catch/log; integration test asserts transient retry and one permanent attempt | Resolved |
| Q30 expiration race | High / correctness, performance | `Jobs/UploadIntentExpirationJob.cs`, RunAsync | Loading eligible rows then saving/deleting later can overwrite/delete an intent consumed concurrently; materializes whole batches | Conditional ExecuteUpdate/ExecuteDelete keep predicates at mutation time; relational tests verify eligible states and retention | Resolved |

### Producer boundary follow-up from the cancellation/nullability audit

| ID / category | Priority / impact | File and section | Problem and technical consequence | Resolution / expected outcome | Status |
| --- | --- | --- | --- | --- | --- |
| Q31 cancellation | High / correctness | Eight create/update/delete queue publishers in Application Tracks/Albums/PlayLists | Broad publication/save catches convert request cancellation into ErrorOr failure and emit error logs | Exclude caller cancellation from failure translation; regression test cancels during publication and proves no album was saved | Resolved |
| Q32 nullability/readability | Medium / readability, maintainability | `Albums/UpdateAlbum.cs`, `PlayLists/UpdatePlayList.cs`, `PlayLists/CreatePlayList.cs` | Paired nullable intent/key temporaries only exist across adjacent branches; playlist creation uses a null-forgiving picture dereference despite having a validated intent | Keep non-null values and publication within the validated branch; derive the original object name directly from the non-null intent | Resolved |

### Category index

1. Critical correctness and reliability: Q01-Q06, Q08, Q10, Q13, Q20, Q24, Q26, Q30-Q31.
2. Unnecessary complexity and overengineering: Q07, Q11, Q16, Q27.
3. Nullability and type safety: Q03, Q06, Q11, Q14, Q23, Q26, Q32; retain the documented boundary/legacy checks.
4. Architecture and separation of concerns: Q01, Q05, Q07, Q19-Q20, Q28.
5. Code duplication: Q07, Q11, Q14, Q27, Q32.
6. Readability and formatting: Q07, Q14, Q25, Q32; all changed C# control-flow statements are expanded onto separate lines.
7. Performance and resource management: Q09-Q10, Q12, Q15, Q17, Q22, Q24, Q29-Q30.
8. File and folder organization: Q16, Q23, Q25, Q27.
9. Testing and verification gaps: Q18; the final report distinguishes actual-broker tests, in-memory tests, subprocess tests and unexecuted crash scenarios.

### Safeguards retained and non-issues

Keep application interfaces even with one infrastructure implementation: they enforce dependency direction and isolate external effects in tests. Keep non-null checks on `GetVariable<T>`: these are deserialized dynamic dictionaries. Keep absent EF lookups, optional playlist/album pictures, checks on nullable legacy owned-picture columns (even where C# says required), optional historical track filenames, nullable legacy saga metadata, and framework-initialized `null!` state/event properties; these represent lifecycle, compatibility or framework initialization. Keep bounded retry, inbox/outbox and compensation result handling. Do not remove nullable state blindly or change serializer/event names. Do not rewrite the playback queue or the unrelated CQRS handlers for personal style.

## Phased implementation plan

| Phase | Priority and issues | Expected files / changes | Dependencies | Verification | Status |
| --- | --- | --- | --- | --- | --- |
| 0 Investigation | All | Read producers, contracts, DI, every activity/consumer/builder/saga, persistence, storage/process/jobs, deployment constraints and existing tests; write this review and individual file inventory | None | Cross-reference publishers, event handlers, endpoints, compensation and persistence | Complete |
| 1 Workflow ownership and fault delivery | Critical/High: Q01, Q03-Q05, Q08, Q11, Q23, Q25, Q27, Q29 | Consumers, state machines, builders, workflow enum/factory, DI/configuration; scoped slip execution, saga-owned creation, validated fault metadata and consistent subscriptions | Phase 0 | Build; in-memory bus tests for creation/terminal ordering, duplicates and all failure branches; verify wire strings/endpoint names | Complete |
| 2 Activity correctness and simplification | High/Medium: Q02, Q06-Q07, Q10, Q13-Q14, Q16, Q24, Q26, Q31-Q32 | Picture/audio/upload-intent/file activities, compensation logs/arguments, delete builder; direct focused methods and real logs, truthful success/failure, folder delete | Phase 1 fault ownership | Targeted success, invalid input, compensation, repeated/missing data and cancellation tests; build nullable warnings | Complete |
| 3 Side-effect lifecycle | High/Medium: Q09, Q12, Q15, Q17, Q30 | Audio process, storage transfer, directory cleanup, relevant hosted jobs | Phases 1-2 | Fake child process cancellation/timeout; controlled temp directory cleanup tests; mocked S3 partial failure; shutdown token propagation | Complete |
| 4 Verification and independent final review | Q18-Q19 and all | Tests, operational docs, this tracker and final report | Phases 1-3 | Restore/build complete solution, run all five suites, real broker test if available; inspect diff for formatting/nullability, contracts and remaining risks | Complete |

## Verification baseline and constraints

SDK 10.0.403 is installed. Restore succeeded (2026-11-09) outside the restricted shell after the restricted invocation exited without diagnostics. ImageSharp advisories above are pre-existing. `docker` and `ffmpeg` are not found on PATH; neither are assumed available. Real RabbitMQ/PostgreSQL/S3 integration results will be recorded only if actually executed. In-memory transport tests do not establish RabbitMQ/PostgreSQL outbox guarantees.

MassTransit 8.5.10's installed XML documentation explicitly provides `RoutingSlip.Execute(ISendEndpointProvider, IPublishEndpoint, CancellationToken)` for outbox-compatible execution. The general [outbox documentation](https://masstransit.io/documentation/patterns/transactional-outbox) explains coordinated outgoing delivery; the [activity guide](https://masstransit.io/documentation/concepts/routing-slips) explains compensation. The implementation stays on the installed version; newer documentation is not authority to introduce newer APIs.

## Implementation log and final verification

- Phase 1 implemented and built: saga-owned creation dispatch, consume-context slip execution, complete source/album fault handling, shared subscriptions, validated/normalized workspace options. Removed three create launchers only after documenting the required coordinated broker rollout.
- Phase 2 implemented and exercised with Courier and relational data: picture compensation logs, truthful audio completion, prior-status restoration, compatible folder-delete flag, intent compensation and simplified Execute methods. Kept legacy nullable-column checks after reviewing the actual EF mapping.
- Phase 3 implemented: bounded subprocess cleanup covering input copy, separate output directory, deterministic workspace paths, partial-upload cleanup, cancellation propagation and atomic expiration/retention. Tests run in a Linux SDK container because the available Docker daemon is in WSL.
- Phase 4 complete: all five suites executed. All 61 Infrastructure tests pass, including real RabbitMQ/PostgreSQL/SeaweedFS success, transient retry, permanent failure and folder deletion. An isolated original-playback comparison passes all 252 Application and 72 API tests, confirming the eight workspace failures come from the preserved user edit. See MessageQueueRefactoringReport.md for exact commands, artifacts and limitations.
- No production deployment, live broker topology, database migration, frontend contract, or existing user edit was changed. Testcontainers created and disposed isolated test resources.

Additional findings Q24-Q32 were added when discovered, with their rationale and proposed resolutions above. None requires a new production package. Test projects reuse the existing relational fixtures through linked source and centrally versioned SQLite packages.

## Individual file inventory and responsibilities

Paths are relative to `BackEnd/`. Historical original paths are kept so the investigation remains traceable. Generated designer companions follow their corresponding migrations.

| File | Responsibility |
| --- | --- |
| `Core/Musify.Application/Albums/CreateAlbum.cs` | Create Album |
| `Core/Musify.Application/Albums/RequestAlbumPictureUpload.cs` | Request Album Picture Upload |
| `Core/Musify.Application/Albums/UpdateAlbum.cs` | Update Album |
| `Core/Musify.Application/Configuration/AlbumConfiguration.cs` | Configuration, defaults and registration: Album Configuration |
| `Core/Musify.Application/Configuration/ApplicationStorageConfiguration.cs` | Configuration, defaults and registration: Application Storage Configuration |
| `Core/Musify.Application/Configuration/ConfigurationDependencyInjection.cs` | Configuration, defaults and registration: Configuration Dependency Injection |
| `Core/Musify.Application/Configuration/PlayListConfiguration.cs` | Configuration, defaults and registration: Play List Configuration |
| `Core/Musify.Application/Configuration/TrackConfiguration.cs` | Configuration, defaults and registration: Track Configuration |
| `Core/Musify.Application/Configuration/UploadIntentConfiguration.cs` | Configuration, defaults and registration: Upload Intent Configuration |
| `Core/Musify.Application/Contracts/AudioTranscodeResult.cs` | Application boundary: Audio Transcode Result |
| `Core/Musify.Application/Contracts/IAudioTranscoderService.cs` | Application boundary: IAudio Transcoder Service |
| `Core/Musify.Application/Contracts/IDatabase.cs` | Application boundary: IDatabase |
| `Core/Musify.Application/Contracts/IDatabaseTransaction.cs` | Application boundary: IDatabase Transaction |
| `Core/Musify.Application/Contracts/IEventBus.cs` | Application boundary: IEvent Bus |
| `Core/Musify.Application/Contracts/IPictureService.cs` | Application boundary: IPicture Service |
| `Core/Musify.Application/Contracts/IStorageService.cs` | Application boundary: IStorage Service |
| `Core/Musify.Application/Events/AlbumPictureProcessed.cs` | Application wire event: Album Picture Processed |
| `Core/Musify.Application/Events/AlbumPictureProcessingFailed.cs` | Application wire event: Album Picture Processing Failed |
| `Core/Musify.Application/Events/AlbumProcessingFailed.cs` | Application wire event: Album Processing Failed |
| `Core/Musify.Application/Events/CreateAlbumResourcesEvent.cs` | Application wire event: Create Album Resources |
| `Core/Musify.Application/Events/CreatePlayListResourcesEvent.cs` | Application wire event: Create Play List Resources |
| `Core/Musify.Application/Events/CreateTrackResourcesEvent.cs` | Application wire event: Create Track Resources |
| `Core/Musify.Application/Events/DeletePlayListEvent.cs` | Application wire event: Delete Play List |
| `Core/Musify.Application/Events/DeleteTrackEvent.cs` | Application wire event: Delete Track |
| `Core/Musify.Application/Events/PlayBackTrackChangedEvent.cs` | Application wire event: Play Back Track Changed |
| `Core/Musify.Application/Events/PlayListPictureProcessed.cs` | Application wire event: Play List Picture Processed |
| `Core/Musify.Application/Events/PlayListPictureProcessingFailed.cs` | Application wire event: Play List Picture Processing Failed |
| `Core/Musify.Application/Events/PlayListProcessingFailed.cs` | Application wire event: Play List Processing Failed |
| `Core/Musify.Application/Events/TrackAudioProcessed.cs` | Application wire event: Track Audio Processed |
| `Core/Musify.Application/Events/TrackAudioProcessingFailed.cs` | Application wire event: Track Audio Processing Failed |
| `Core/Musify.Application/Events/TrackPictureProcessed.cs` | Application wire event: Track Picture Processed |
| `Core/Musify.Application/Events/TrackPictureProcessingFailed.cs` | Application wire event: Track Picture Processing Failed |
| `Core/Musify.Application/Events/TrackProcessingFailed.cs` | Application wire event: Track Processing Failed |
| `Core/Musify.Application/Events/UpdateAlbumPictureEvent.cs` | Application wire event: Update Album Picture |
| `Core/Musify.Application/Events/UpdateAlbumPictureSourceEvent.cs` | Application wire event: Update Album Picture Source |
| `Core/Musify.Application/Events/UpdatePlayListPictureEvent.cs` | Application wire event: Update Play List Picture |
| `Core/Musify.Application/Events/UpdatePlayListPictureSourceEvent.cs` | Application wire event: Update Play List Picture Source |
| `Core/Musify.Application/Events/UpdateTrackAudioEvent.cs` | Application wire event: Update Track Audio |
| `Core/Musify.Application/Events/UpdateTrackPictureEvent.cs` | Application wire event: Update Track Picture |
| `Core/Musify.Application/Events/UpdateTrackPictureSourceEvent.cs` | Application wire event: Update Track Picture Source |
| `Core/Musify.Application/PlayBack/Services/PlayBackService.cs` | Play Back Service |
| `Core/Musify.Application/PlayLists/CreatePlayList.cs` | Create Play List |
| `Core/Musify.Application/PlayLists/DeletePlayList.cs` | Delete Play List |
| `Core/Musify.Application/PlayLists/RequestPlayListPictureUpload.cs` | Request Play List Picture Upload |
| `Core/Musify.Application/PlayLists/UpdatePlayList.cs` | Update Play List |
| `Core/Musify.Application/Services/UploadIntentValidator.cs` | Upload Intent Validator |
| `Core/Musify.Application/Shared/StorageKey.cs` | Storage Key |
| `Core/Musify.Application/Tracks/CreateTrack.cs` | Create Track |
| `Core/Musify.Application/Tracks/DeleteTrack.cs` | Delete Track |
| `Core/Musify.Application/Tracks/RequestTrackPictureUpload.cs` | Request Track Picture Upload |
| `Core/Musify.Application/Tracks/RequestTrackUploadUrls.cs` | Request Track Upload Urls |
| `Core/Musify.Application/Tracks/UpdateTrack.cs` | Update Track |
| `Core/Musify.Domain/Entities/Album.cs` | Persisted domain data/state: Album |
| `Core/Musify.Domain/Entities/PlayList.cs` | Persisted domain data/state: Play List |
| `Core/Musify.Domain/Entities/Track.cs` | Persisted domain data/state: Track |
| `Core/Musify.Domain/Entities/Upload.cs` | Persisted domain data/state: Upload |
| `Core/Musify.Domain/Entities/UploadIntent.cs` | Persisted domain data/state: Upload Intent |
| `Core/Musify.Domain/ValueObjects/AlbumPictures.cs` | Persisted domain data/state: Album Pictures |
| `Core/Musify.Domain/ValueObjects/LifeCycleStatus.cs` | Persisted domain data/state: Life Cycle Status |
| `Core/Musify.Domain/ValueObjects/PlayListPictures.cs` | Persisted domain data/state: Play List Pictures |
| `Core/Musify.Domain/ValueObjects/ProcessingStatus.cs` | Persisted domain data/state: Processing Status |
| `Core/Musify.Domain/ValueObjects/TrackAudio.cs` | Persisted domain data/state: Track Audio |
| `Core/Musify.Domain/ValueObjects/TrackPictures.cs` | Persisted domain data/state: Track Pictures |
| `Core/Musify.Domain/ValueObjects/UploadIntentPurpose.cs` | Persisted domain data/state: Upload Intent Purpose |
| `Core/Musify.Domain/ValueObjects/UploadIntentStatus.cs` | Persisted domain data/state: Upload Intent Status |
| `Core/Musify.Domain/ValueObjects/UploadState.cs` | Persisted domain data/state: Upload State |
| `Core/Musify.Infrastructure/Configuration/AudioConfiguration.cs` | Configuration, defaults and registration: Audio Configuration |
| `Core/Musify.Infrastructure/Configuration/DatabaseConfiguration.cs` | Configuration, defaults and registration: Database Configuration |
| `Core/Musify.Infrastructure/Configuration/InfrastructureStorageConfiguration.cs` | Configuration, defaults and registration: Infrastructure Storage Configuration |
| `Core/Musify.Infrastructure/Configuration/MassTransitConfiguration.cs` | Configuration, defaults and registration: Mass Transit Configuration |
| `Core/Musify.Infrastructure/Configuration/WorkerConfiguration.cs` | Configuration, defaults and registration: Worker Configuration |
| `Core/Musify.Infrastructure/Configuration/WorkerRoutes.cs` | Configuration, defaults and registration: Worker Routes |
| `Core/Musify.Infrastructure/Jobs/DailyMixGenerationJob.cs` | Scheduled/hosted work: Daily Mix Generation Job |
| `Core/Musify.Infrastructure/Jobs/ListeningHistoryCleanupJob.cs` | Scheduled/hosted work: Listening History Cleanup Job |
| `Core/Musify.Infrastructure/Jobs/TemporalUploadsCleanupJob.cs` | Scheduled/hosted work: Temporal Uploads Cleanup Job |
| `Core/Musify.Infrastructure/Jobs/UploadIntentExpirationJob.cs` | Scheduled/hosted work: Upload Intent Expiration Job |
| `Core/Musify.Infrastructure/MassTransit/Activities/Albums/MarkAlbumAsFailedActivity.cs` | Workflow step: Mark Album As Failed |
| `Core/Musify.Infrastructure/MassTransit/Activities/Albums/PublishAlbumPictureProcessingEventActivity.cs` | Workflow step: Publish Album Picture Processing Event |
| `Core/Musify.Infrastructure/MassTransit/Activities/Audio/GenerateAudioWorkflowPathsActivity.cs` | Workflow step: Generate Audio Workflow Paths |
| `Core/Musify.Infrastructure/MassTransit/Activities/Audio/TranscodeAudioActivity.cs` | Workflow step: Transcode Audio |
| `Core/Musify.Infrastructure/MassTransit/Activities/Audio/UpdateTrackAudioActivity.cs` | Workflow step: Update Track Audio |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/CopyFileInBucketActivity.cs` | Workflow step: Copy File In Bucket |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/DownloadFileFromBucketActivity.cs` | Workflow step: Download File From Bucket |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/DownloadFileFromUrlActivity.cs` | Workflow step: Download File From Url |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/RemoveFileFromBucketActivity.cs` | Workflow step: Remove File From Bucket |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/TransferFilesToBucketActivity.cs` | Workflow step: Transfer Files To Bucket |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/UploadFileToBucketActivity.cs` | Workflow step: Upload File To Bucket |
| `Core/Musify.Infrastructure/MassTransit/Activities/Pictures/GeneratePictureWorkflowPathsActivity.cs` | Workflow step: Generate Picture Workflow Paths |
| `Core/Musify.Infrastructure/MassTransit/Activities/Pictures/ResizePictureActivity.cs` | Workflow step: Resize Picture |
| `Core/Musify.Infrastructure/MassTransit/Activities/Pictures/UpdateAlbumPictureActivity.cs` | Workflow step: Update Album Picture |
| `Core/Musify.Infrastructure/MassTransit/Activities/Pictures/UpdatePlayListPictureActivity.cs` | Workflow step: Update Play List Picture |
| `Core/Musify.Infrastructure/MassTransit/Activities/Pictures/UpdateTrackPictureActivity.cs` | Workflow step: Update Track Picture |
| `Core/Musify.Infrastructure/MassTransit/Activities/PlayLists/DeletePlayListFromDbActivity.cs` | Workflow step: Delete Play List From Db |
| `Core/Musify.Infrastructure/MassTransit/Activities/PlayLists/MarkPlayListAsFailedActivity.cs` | Workflow step: Mark Play List As Failed |
| `Core/Musify.Infrastructure/MassTransit/Activities/PlayLists/MarkPlayListAsRemovingActivity.cs` | Workflow step: Mark Play List As Removing |
| `Core/Musify.Infrastructure/MassTransit/Activities/PlayLists/PublishPlayListPictureProcessingEventActivity.cs` | Workflow step: Publish Play List Picture Processing Event |
| `Core/Musify.Infrastructure/MassTransit/Activities/Tracks/DeleteTrackFromDbActivity.cs` | Workflow step: Delete Track From Db |
| `Core/Musify.Infrastructure/MassTransit/Activities/Tracks/MarkTrackAsFailedActivity.cs` | Workflow step: Mark Track As Failed |
| `Core/Musify.Infrastructure/MassTransit/Activities/Tracks/MarkTrackAsRemovingActivity.cs` | Workflow step: Mark Track As Removing |
| `Core/Musify.Infrastructure/MassTransit/Activities/Tracks/PublishTrackPictureProcessingEventActivity.cs` | Workflow step: Publish Track Picture Processing Event |
| `Core/Musify.Infrastructure/MassTransit/Activities/Tracks/PublishTrackProcessingEventsActivity.cs` | Workflow step: Publish Track Processing Events |
| `Core/Musify.Infrastructure/MassTransit/Activities/UploadIntents/ConsumeUploadIntentsActivity.cs` | Workflow step: Consume Upload Intents |
| `Core/Musify.Infrastructure/MassTransit/Arguments/ConsumeUploadIntentsArguments.cs` | Courier wire input: Consume Upload Intents |
| `Core/Musify.Infrastructure/MassTransit/Arguments/CopyFileInBucketArguments.cs` | Courier wire input: Copy File In Bucket |
| `Core/Musify.Infrastructure/MassTransit/Arguments/DeletePlayListFromDbArguments.cs` | Courier wire input: Delete Play List From Db |
| `Core/Musify.Infrastructure/MassTransit/Arguments/DeleteTrackFromDbArguments.cs` | Courier wire input: Delete Track From Db |
| `Core/Musify.Infrastructure/MassTransit/Arguments/DownloadFileFromBucketArguments.cs` | Courier wire input: Download File From Bucket |
| `Core/Musify.Infrastructure/MassTransit/Arguments/DownloadFileFromUrlArguments.cs` | Courier wire input: Download File From Url |
| `Core/Musify.Infrastructure/MassTransit/Arguments/GenerateAudioWorkflowPathsArguments.cs` | Courier wire input: Generate Audio Workflow Paths |
| `Core/Musify.Infrastructure/MassTransit/Arguments/GeneratePictureWorkflowPathsArguments.cs` | Courier wire input: Generate Picture Workflow Paths |
| `Core/Musify.Infrastructure/MassTransit/Arguments/MarkAlbumAsFailedArguments.cs` | Courier wire input: Mark Album As Failed |
| `Core/Musify.Infrastructure/MassTransit/Arguments/MarkPlayListAsFailedArguments.cs` | Courier wire input: Mark Play List As Failed |
| `Core/Musify.Infrastructure/MassTransit/Arguments/MarkPlayListAsRemovingArguments.cs` | Courier wire input: Mark Play List As Removing |
| `Core/Musify.Infrastructure/MassTransit/Arguments/MarkTrackAsFailedArguments.cs` | Courier wire input: Mark Track As Failed |
| `Core/Musify.Infrastructure/MassTransit/Arguments/MarkTrackAsRemovingArguments.cs` | Courier wire input: Mark Track As Removing |
| `Core/Musify.Infrastructure/MassTransit/Arguments/PublishAlbumPictureProcessingEventArguments.cs` | Courier wire input: Publish Album Picture Processing Event |
| `Core/Musify.Infrastructure/MassTransit/Arguments/PublishPlayListPictureProcessingEventArguments.cs` | Courier wire input: Publish Play List Picture Processing Event |
| `Core/Musify.Infrastructure/MassTransit/Arguments/PublishTrackPictureProcessingEventArguments.cs` | Courier wire input: Publish Track Picture Processing Event |
| `Core/Musify.Infrastructure/MassTransit/Arguments/PublishTrackProcessingEventsArguments.cs` | Courier wire input: Publish Track Processing Events |
| `Core/Musify.Infrastructure/MassTransit/Arguments/RemoveFileFromBucketArguments.cs` | Courier wire input: Remove File From Bucket |
| `Core/Musify.Infrastructure/MassTransit/Arguments/ResizePictureLocalArguments.cs` | Courier wire input: Resize Picture Local |
| `Core/Musify.Infrastructure/MassTransit/Arguments/TranscodeAudioArguments.cs` | Courier wire input: Transcode Audio |
| `Core/Musify.Infrastructure/MassTransit/Arguments/TransferFilesToBucketArguments.cs` | Courier wire input: Transfer Files To Bucket |
| `Core/Musify.Infrastructure/MassTransit/Arguments/UpdateAlbumPictureArguments.cs` | Courier wire input: Update Album Picture |
| `Core/Musify.Infrastructure/MassTransit/Arguments/UpdatePlayListPictureArguments.cs` | Courier wire input: Update Play List Picture |
| `Core/Musify.Infrastructure/MassTransit/Arguments/UpdateTrackAudioArguments.cs` | Courier wire input: Update Track Audio |
| `Core/Musify.Infrastructure/MassTransit/Arguments/UpdateTrackPictureArguments.cs` | Courier wire input: Update Track Picture |
| `Core/Musify.Infrastructure/MassTransit/Arguments/UploadFileToBucketArguments.cs` | Courier wire input: Upload File To Bucket |
| `Core/Musify.Infrastructure/MassTransit/Consumers/AlbumProcessingFailedConsumer.cs` | Message handling: Album Processing Failed |
| `Core/Musify.Infrastructure/MassTransit/Consumers/CreateAlbumConsumer.cs` | Message handling: Create Album; original file removed/moved during refactoring |
| `Core/Musify.Infrastructure/MassTransit/Consumers/CreatePlayListConsumer.cs` | Message handling: Create Play List; original file removed/moved during refactoring |
| `Core/Musify.Infrastructure/MassTransit/Consumers/CreateTrackConsumer.cs` | Message handling: Create Track; original file removed/moved during refactoring |
| `Core/Musify.Infrastructure/MassTransit/Consumers/DeletePlayListConsumer.cs` | Message handling: Delete Play List |
| `Core/Musify.Infrastructure/MassTransit/Consumers/DeleteTrackConsumer.cs` | Message handling: Delete Track |
| `Core/Musify.Infrastructure/MassTransit/Consumers/EndpointHelper.cs` | Message handling: Endpoint Helper; original file removed/moved during refactoring |
| `Core/Musify.Infrastructure/MassTransit/Consumers/PlayListProcessingFailedConsumer.cs` | Message handling: Play List Processing Failed |
| `Core/Musify.Infrastructure/MassTransit/Consumers/ProcessingSlipFaultConsumer.cs` | Message handling: Processing Slip Fault |
| `Core/Musify.Infrastructure/MassTransit/Consumers/RoutingSlipCleanUpConsumer.cs` | Message handling: Routing Slip Clean Up |
| `Core/Musify.Infrastructure/MassTransit/Consumers/TrackProcessingFailedConsumer.cs` | Message handling: Track Processing Failed |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdateAlbumPictureConsumer.cs` | Message handling: Update Album Picture |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdateAlbumPictureSourceConsumer.cs` | Message handling: Update Album Picture Source |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdatePlayListPictureConsumer.cs` | Message handling: Update Play List Picture |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdatePlayListPictureSourceConsumer.cs` | Message handling: Update Play List Picture Source |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdateTrackAudioConsumer.cs` | Message handling: Update Track Audio |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdateTrackPictureConsumer.cs` | Message handling: Update Track Picture |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdateTrackPictureSourceConsumer.cs` | Message handling: Update Track Picture Source |
| `Core/Musify.Infrastructure/MassTransit/DependencyInjection/MassTransitDependencyInjection.Options.cs` | Mass Transit Dependency Injection.Options; original file removed/moved during refactoring |
| `Core/Musify.Infrastructure/MassTransit/DependencyInjection/MassTransitDependencyInjection.Registration.cs` | Mass Transit Dependency Injection.Registration |
| `Core/Musify.Infrastructure/MassTransit/DependencyInjection/MassTransitDependencyInjection.cs` | Mass Transit Dependency Injection |
| `Core/Musify.Infrastructure/MassTransit/Logs/ConsumeUploadIntentsLog.cs` | Compensation wire data: Consume Upload Intents |
| `Core/Musify.Infrastructure/MassTransit/Logs/CopyFileInBucketLog.cs` | Compensation wire data: Copy File In Bucket |
| `Core/Musify.Infrastructure/MassTransit/Logs/DownloadFileFromBucketLog.cs` | Compensation wire data: Download File From Bucket |
| `Core/Musify.Infrastructure/MassTransit/Logs/DownloadFileFromUrlLog.cs` | Compensation wire data: Download File From Url |
| `Core/Musify.Infrastructure/MassTransit/Logs/GeneratePictureWorkflowPathsLog.cs` | Compensation wire data: Generate Picture Workflow Paths; original file removed/moved during refactoring |
| `Core/Musify.Infrastructure/MassTransit/Logs/ResizePictureLog.cs` | Compensation wire data: Resize Picture |
| `Core/Musify.Infrastructure/MassTransit/Logs/TranscodeAudioLog.cs` | Compensation wire data: Transcode Audio |
| `Core/Musify.Infrastructure/MassTransit/Logs/TransferFilesToBucketLog.cs` | Compensation wire data: Transfer Files To Bucket |
| `Core/Musify.Infrastructure/MassTransit/Logs/UpdateAlbumPictureLog.cs` | Compensation wire data: Update Album Picture |
| `Core/Musify.Infrastructure/MassTransit/Logs/UpdatePlayListPictureLog.cs` | Compensation wire data: Update Play List Picture |
| `Core/Musify.Infrastructure/MassTransit/Logs/UpdateTrackAudioLog.cs` | Compensation wire data: Update Track Audio |
| `Core/Musify.Infrastructure/MassTransit/Logs/UpdateTrackPictureLog.cs` | Compensation wire data: Update Track Picture |
| `Core/Musify.Infrastructure/MassTransit/Logs/UploadFileToBucketLog.cs` | Compensation wire data: Upload File To Bucket |
| `Core/Musify.Infrastructure/MassTransit/MassTransitEventBus.cs` | Mass Transit Event Bus |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/ActivityNames.cs` | Activity Names |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/AlbumPictureSourceRoutingSlipBuilder.cs` | Constructs ordered Album Picture Source workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/AudioWorkflowRoutingSlipBuilder.cs` | Constructs ordered Audio Workflow workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/CreateTrackRoutingSlipBuilder.cs` | Constructs ordered Create Track workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/DeletePlayListRoutingSlipBuilder.cs` | Constructs ordered Delete Play List workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/DeleteTrackRoutingSlipBuilder.cs` | Constructs ordered Delete Track workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/PictureWorkflowRoutingSlipBuilder.cs` | Constructs ordered Picture Workflow workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/PlayListPictureSourceRoutingSlipBuilder.cs` | Constructs ordered Play List Picture Source workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/TrackPictureSourceRoutingSlipBuilder.cs` | Constructs ordered Track Picture Source workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/EndpointHelper.cs` | Endpoint Helper |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/ProcessingWorkflowKind.cs` | Processing Workflow Kind |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/RoutingSlipBuilderFactory.cs` | Routing Slip Builder Factory |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/RoutingSlipVariableNames.cs` | Routing Slip Variable Names |
| `Core/Musify.Infrastructure/MassTransit/Sagas/AlbumProcessingState.cs` | Persisted saga state: Album Processing State |
| `Core/Musify.Infrastructure/MassTransit/Sagas/AlbumProcessingStateMachine.cs` | Saga transitions and creation dispatch: Album Processing State Machine |
| `Core/Musify.Infrastructure/MassTransit/Sagas/PlayListProcessingState.cs` | Persisted saga state: Play List Processing State |
| `Core/Musify.Infrastructure/MassTransit/Sagas/PlayListProcessingStateMachine.cs` | Saga transitions and creation dispatch: Play List Processing State Machine |
| `Core/Musify.Infrastructure/MassTransit/Sagas/TrackProcessingState.cs` | Persisted saga state: Track Processing State |
| `Core/Musify.Infrastructure/MassTransit/Sagas/TrackProcessingStateMachine.cs` | Saga transitions and creation dispatch: Track Processing State Machine |
| `Core/Musify.Infrastructure/Observability/OpenTelemetryDependencyInjection.cs` | Open Telemetry Dependency Injection |
| `Core/Musify.Infrastructure/Persistence/AuditableEntityInterceptor.cs` | Auditable Entity Interceptor |
| `Core/Musify.Infrastructure/Persistence/Database.cs` | Database |
| `Core/Musify.Infrastructure/Persistence/DatabaseDependencyInjection.cs` | Database Dependency Injection |
| `Core/Musify.Infrastructure/Persistence/Migrations/20260705123932_AddTrackProcessingStateSaga.cs` | Existing queue/outbox/saga schema migration |
| `Core/Musify.Infrastructure/Persistence/Migrations/20260705124807_AddTrackProcessingSagaKeys.cs` | Existing queue/outbox/saga schema migration |
| `Core/Musify.Infrastructure/Persistence/Migrations/20260705125356_AddPlayListProcessingStateSaga.cs` | Existing queue/outbox/saga schema migration |
| `Core/Musify.Infrastructure/Persistence/Migrations/20260910125022_AddAlbumProcessingStateSaga.cs` | Existing queue/outbox/saga schema migration |
| `Core/Musify.Infrastructure/Persistence/Migrations/DatabaseModelSnapshot.cs` | Existing generated EF model |
| `Core/Musify.Infrastructure/Services/AudioTranscoderService.cs` | Audio Transcoder Service |
| `Core/Musify.Infrastructure/Services/PictureService.cs` | Picture Service |
| `Core/Musify.Infrastructure/Services/ServicesDependencyInjection.cs` | Services Dependency Injection |
| `Core/Musify.Infrastructure/Services/StorageService.cs` | Storage Service |
| `Directory.Build.props` | Directory.Build |
| `Directory.Packages.props` | Directory.Packages |
| `Hosts/Musify.Api/Extensions/ServiceCollectionExtensions.cs` | Service Collection Extensions |
| `Hosts/Musify.Api/PlayBack/PlayBackChangedConsumer.cs` | Play Back Changed Consumer |
| `Hosts/Musify.Api/Program.cs` | Program |
| `Hosts/Musify.Worker/Program.cs` | Program |
| `Hosts/Musify.Worker/appsettings.Development.json` | Configuration, defaults and registration: appsettings.Development |
| `Hosts/Musify.Worker/appsettings.json` | Configuration, defaults and registration: appsettings |
| `Musify.slnx` | Musify |
| `Tests/Musify.Application.Tests/TestSupport/TestDatabase.cs` | Shared real SQLite test context implementing IDatabase (linked into Infrastructure tests) |
| `Tests/Musify.Application.Tests/TestSupport/TestEntities.cs` | Shared valid domain fixtures (linked into Infrastructure tests) |
| `Tests/Musify.Infrastructure.Tests/Infrastructure.Tests.csproj` | Verification: Infrastructure. |
| `Tests/Musify.Infrastructure.Tests/Messaging/AudioWorkflowTests.cs` | Verification: Audio Workflow |
| `Tests/Musify.Infrastructure.Tests/Messaging/PictureActivityTests.cs` | Verification: Picture Activity |
| `Tests/Musify.Infrastructure.Tests/Messaging/ProcessingSagaTests.cs` | Verification: Processing Saga |
| `Tests/Musify.Infrastructure.Tests/Messaging/ProcessingSlipFaultConsumerTests.cs` | Verification: Processing Slip Fault Consumer |
| `Tests/Musify.Infrastructure.Tests/Messaging/RabbitMqProcessingTests.cs` | Verification: Rabbit Mq Processing |
| `Tests/Musify.Infrastructure.Tests/Messaging/RoutingSlipBuilderTests.cs` | Verification: Routing Slip Builder |
| `Tests/Musify.Infrastructure.Tests/Messaging/RoutingSlipCleanupTests.cs` | Verification: Routing Slip Cleanup |
| `Tests/Musify.Infrastructure.Tests/Messaging/UploadIntentActivityTests.cs` | Verification: Upload Intent Activity |
| `Tests/Musify.Infrastructure.Tests/Messaging/UploadIntentExpirationTests.cs` | Verification: Upload Intent Expiration |
| `Tests/Musify.Infrastructure.Tests/Messaging/WorkerConfigurationTests.cs` | Verification: Worker Configuration |
| `Tests/Musify.Infrastructure.Tests/Services/AudioTranscoderLifecycleTests.cs` | Verification: Audio Transcoder Lifecycle |
| `Tests/Musify.Infrastructure.Tests/Services/StorageTransferFailureTests.cs` | Verification: Storage Transfer Failure |
| `Tests/Musify.Infrastructure.Tests/TestSupport/InfrastructureTestFixture.cs` | Isolated PostgreSQL/SeaweedFS test containers and migrations |
| `global.json` | global |
| `Tests/Musify.Application.Tests/Albums/CreateAlbumCancellationTests.cs` | Cancels publication at the application boundary and verifies that no album is persisted |
