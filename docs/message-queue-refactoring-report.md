# Message queue refactoring report

Completed on 2026-11-09. The investigation and prioritized plan were written before implementation in [message-queue-review.md](message-queue-review.md). That document now contains the completed phase tracker, all 32 findings with paths, reasons, priorities, proposed resolutions and statuses, and an individual inventory of 222 original/final files and dependencies.

## Result and scope

The queue implementation now has one owner for creation orchestration, coordinates routing-slip dispatch with its scoped outbox, reports source and album failures, returns actual compensation data, and handles process/filesystem/storage lifetimes more directly. Domain, Application, Infrastructure and Host boundaries remain intact. No new production dependency, database migration, HTTP contract or frontend change was introduced.

Twenty-eight findings are resolved, three are explicitly deferred, and the distributed-filesystem concern is documented as a deployment constraint rather than implemented as a speculative scaling feature. There are no pending implementation phases. The existing user changes in `Core/Musify.Application/PlayBack/Services/PlayBackService.cs` were preserved exactly; they account for eight failures in the working-tree test run.

## Original architecture and main problems

API handlers already used a valid application event-bus boundary and EF bus outbox. RabbitMQ independently delivered creation events to resource-launch consumers and persisted sagas. Launch consumers called `IBus.Execute`, bypassing the scoped outbox, and processing could finish before saga insertion. Courier source workflows copied originals, consumed intents and published derivative jobs. Picture/audio workflows used local files, S3, EF updates and success events; saga failures started separate cleanup slips.

The architecture's underlying tools were appropriate. The implementation had concrete gaps: source-copy failures never reached sagas; album faults were omitted; picture compensation logs were discarded; empty audio keys could announce success; deletion treated an audio folder as an object; and subprocess cancellation could leave ffmpeg running. Repeated catch/log/rethrow blocks and secondary database writes obscured failure ownership. Expiration selected rows and mutated them later, allowing a race with consumption.

## Final execution flow

```mermaid
flowchart TD
    A[API validates upload intent] --> B[Save entity and outgoing event in EF outbox]
    B --> C[RabbitMQ creation event]
    C --> D[Persist saga and outgoing source slip together]
    D --> E[Copy originals and consume intents]
    E --> F[Publish derivative processing events]
    F --> G[Picture download, resize, upload and EF update]
    F --> H[Audio download, transcode, upload and EF update]
    G --> I[Completion event]
    H --> I
    I --> J[Saga completes after required branches]
    E --> K[Terminal workflow fault]
    G --> K
    H --> K
    K --> L[Compensate completed activities and report failure]
    L --> M[Persist failed state before storage cleanup]
    G --> N[Clean local directory on terminal event]
    H --> N
```

Albums and playlists use the picture branch. Picture replacements use their existing consumers rather than creation sagas. Delete slips mark removing, remove original/derivative storage resources and then delete the entity. Playback notifications continue through the application outbox to the API's SignalR consumer; the playback algorithm itself was not refactored.

## Complete issue disposition

The review document contains the full per-issue technical details; this is the final disposition of every finding.

| ID | Finding | Priority | Final status |
| --- | --- | --- | --- |
| Q01 | Direct bus routing-slip dispatch bypassed the scoped outbox/token | Critical | Resolved |
| Q02 | Picture activities created but discarded compensation logs | High | Resolved |
| Q03 | Missing album fault branch and silent invalid metadata handling | High | Resolved |
| Q04 | Source-copy/intent workflows lacked fault subscriptions | High | Resolved |
| Q05 | Independent creation consumers raced saga initialization | High | Resolved |
| Q06 | Audio completion could report success without valid output | High | Resolved |
| Q07 | Repeated Execute catches and conflicting failure persistence | Medium | Resolved |
| Q08 | Storage cleanup postponed failure state; unfinished track flags stayed pending | High | Resolved |
| Q09 | Process timeout excluded input copy; cancellation left subprocesses alive | High | Resolved |
| Q10 | Processed audio folder used single-object deletion | High | Resolved |
| Q11 | Duplicated slip setup and fabricated empty correlation IDs | Medium | Resolved |
| Q12 | Unconfined recursive cleanup and warnings on normal repeat cleanup | High | Resolved |
| Q13 | Missing intents were accepted and compensation resurrected unchanged intents | Medium | Resolved |
| Q14 | Redundant EF Update calls, repeated key composition and misleading type patterns | Medium | Resolved; legacy database null checks retained |
| Q15 | Transfer helper/resource duplication and uncompensated partial uploads | Medium | Resolved for caught failures; crash limitation documented |
| Q16 | Dead log type and an unused URL workflow | Low | Resolved: dead log removed; deployed URL endpoint retained for compatibility |
| Q17 | Cleanup swallowed cancellation and continued per-object error handling | Medium | Resolved |
| Q18 | No dedicated messaging/workflow regression coverage | High | Resolved: 37 targeted tests added and executed |
| Q19 | Incorrect delivery-guarantee documentation and missing worker telemetry wiring | Medium | Resolved; existing worker/deployment telemetry settings reused |
| Q20 | Distinct concurrent updates have no operation/version correlation | High | Deferred: coordinated contract, persistence and conditional-update design |
| Q21 | Legacy processing columns and failed-saga retention | Low | Deferred: schema/retention rollout policy |
| Q22 | Existing ImageSharp vulnerability advisories | High | Deferred: dedicated dependency/API migration and image regression work |
| Q23 | Nested workspace settings were not validated consistently | Medium | Resolved; relative development paths remain supported |
| Q24 | Destructive transcode input handling and changing paths on replay | High | Resolved |
| Q25 | Service class/filename mismatch and routing helper under Consumers | Low | Resolved |
| Q26 | Compensation hid previously completed data by always restoring Failed | High | Resolved; prior status captured with backward-compatible defaults |
| Q27 | Private options helper duplicated an existing shared helper | Low | Resolved |
| Q28 | Local paths assume a shared filesystem across activities | High | Not applicable to current single worker; scaling constraint documented |
| Q29 | Permanent missing-object failures retried and produced duplicate logs | Medium | Resolved; transient retries retained and verified |
| Q30 | Expiration/retention could overwrite/delete concurrently consumed intents | High | Resolved with conditional SQL mutations |
| Q31 | Queue publishers translated caller cancellation into failure results | High | Resolved with cancellation-aware filters and a publication-boundary regression test |
| Q32 | Adjacent update branches required paired nullable temporaries and a null-forgiving picture access | Medium | Resolved with branch-local non-null values and the validated intent's object name |

## Plan completion and implemented improvements

| Phase | Completion | Result and verification |
| --- | --- | --- |
| 0: investigate and plan | Complete before code changes | Traced producers, every consumer/activity/builder/saga, contracts, DI, EF transactions, storage, subprocesses, scheduled jobs, telemetry, deployment assumptions and tests |
| 1: workflow ownership/fault delivery | Complete | Saga-owned creation; consume-context slip dispatch; shared metadata/subscriptions; typed workflow kinds preserving string values; complete failure routing; normalized workspace options; real-broker and saga tests |
| 2: activity correctness/simplification | Complete | Compensation logs/prior statuses; tracked EF updates; truthful audio completion; compatible folder delete; selective intent compensation; Courier compensation, contract and legacy-column tests |
| 3: side-effect lifecycle | Complete | One process timeout lifetime, process-tree shutdown, retained input/separate outputs, deterministic workspaces, partial-upload cleanup, propagated cancellation, atomic expiration; subprocess/storage/relational tests |
| 4: verification/final independent review | Complete | Full backend restore/build, all five suites, final Infrastructure rerun with actual queue/storage/database, isolated playback comparison, source/diff/formatting review and operational documentation |

The second review specifically checked dynamic message boundaries, default-value compatibility, EF-owned-column nullability, asynchronous lifetimes, compensation reachability, DI lifetimes, retry exhaustion, queue topology and local filesystem assumptions. It retained legacy-null checks, captured prior processing statuses and replaced stale expiration mutations with conditional SQL. All changed C# uses block namespaces and separate-line control flow. The pre-existing playback whitespace change was deliberately left intact.

## Complexity removed, architecture and type safety

- Removed three creation launch consumers after moving dispatch into saga initialization; no new orchestration abstraction or production package replaced them.
- Consolidated common slip metadata/subscriptions in one infrastructure helper and reused the existing validated-options and storage-key helpers.
- Removed repeated Execute catch/log/rethrow blocks, nested attempts to save failed state during an already failing operation, redundant EF Update calls on tracked rows, an unused log type, and the forwarding async state machine/null guard in the event-bus adapter.
- Removed transfer counters that could never report failure on the successful return path, the duplicate path combination and undisposed TransferUtility instance; reused the existing upload path and retained compensation keys.
- Replaced workflow-kind string constants with a typed enum while explicitly preserving the existing wire strings. Added no speculative generic workflow framework or new interfaces.
- Removed paired nullable intent/key temporaries in album/playlist updates and the playlist creation null-forgiving picture dereference. Publication now stays inside the validated input branch.
- Omitted absent correlation instead of inventing `Guid.Empty`. Kept nullable historical filenames, optional owned pictures, legacy saga metadata and framework-initialized state-machine properties where absence/initialization is meaningful.
- Retained checks on deserialized dynamic routing variables and nullable legacy EF columns. A non-nullable C# property was not treated as proof that old database rows are valid.
- Kept the application event-bus, database and external-service interfaces: each still supplies an architectural/test boundary.
- Moved the routing endpoint helper into RoutingSlip, separated WorkerRoutes into its own file, and aligned the AudioTranscoderService class name with its file and DI registration.

## Reliability and compatibility

Creation state and initial workflow dispatch now use the same persisted saga/outbox path. Consumer launches use scoped providers and cancellation. Source faults and album faults reach the existing failure events. Failure marking precedes cleanup, and unfinished track branches leave in-progress state. Compensation carries the actual previous values/statuses and tolerates legitimate repeated deletion/compensation outcomes.

The five bounded exponential transient retries remain. Invalid arguments and S3 missing objects do not retry. The real-broker test injects one transient S3 copy failure and verifies exactly two copy calls for success, then verifies one call for a permanent missing source and the resulting persisted failed saga/entity.

ffmpeg timeout now includes stdin copying. Cancellation stops the process tree and bounds cleanup waits. The original input survives activity execution; only the separate output directory is uploaded. Duration keeps fractional seconds. Partial uploads attempt bounded cleanup before the original failure is rethrown. Expiration and retention apply their lifecycle predicates in SQL at mutation time. All eight application queue publishers preserve caller cancellation instead of converting it into ErrorOr failure/logging.

Existing message names/fields, saga schema, routing variables and activity queue names remain. New `IsFolder` and prior-status log fields are additive and have compatibility defaults. Existing application event records were not changed. No OpenAPI/client regeneration or migration is necessary.

Creation consumer queues are intentionally retired. **Deployment requires draining workflows and the three old create-consumer queues, stopping old workers, removing the drained obsolete queues/bindings, then starting the new workers.** Overlapping old/new workers would duplicate dispatch; retaining obsolete bound queues would accumulate events. The exact procedure is in [media-processing.md](media-processing.md). No live deployment/topology change was performed.

## Executed builds and tests

The installed Windows SDK is 10.0.403. `dotnet restore Musify.slnx --ignore-failed-sources` and the final complete Windows solution build succeeded. The final Windows build has **0 errors and 25 existing NU1902/NU1903 advisory warnings** associated with ImageSharp across dependent projects; no C# compiler, nullable or test-analyzer warnings remain.

The complete solution also restored/built inside the cached Linux SDK 10.0.403 container with separate temporary artifacts. NuGet audit was disabled for that cached comparison build after the Windows audit had already recorded the dependency warnings; its zero-warning result does not mean the advisory was fixed.

The initial `dotnet test` invocation selected zero tests and reported a handshake failure (exit 5). No tests are counted from that invocation. Actual tests ran through the installed xUnit executable runner, for example:

```text
dotnet <test-output>/Musify.Infrastructure.Tests.dll -noLogo -result-trx <results>/Infrastructure.trx
```

Docker is available through WSL rather than the Windows shell. Tests ran in a disposable SDK container with the existing Docker socket and isolated Testcontainers PostgreSQL, SeaweedFS and RabbitMQ instances. Existing application/shared-service containers and their data were not modified. Test containers and the SDK runner were disposed after the runs.

Latest working-tree suite results (the full run plus the final focused Infrastructure rerun):

| Suite | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Domain | 18 | 0 | 0 |
| Application | 246 | 6 | 0 |
| Infrastructure | 61 | 0 | 0 |
| API | 70 | 2 | 0 |
| StreamingGateway | 23 | 0 | 0 |
| Total | 418 | 8 | 0 |

All **37 newly added tests pass**, including the actual-broker test. The eight other failures are playback tests. An isolated comparison substituted only HEAD's original PlayBackService as compiler input, with all queue refactorings present and the workspace file untouched: **Application 252/252 and API 72/72 passed**. This establishes the failures' relationship to the pre-existing playback edit rather than assuming that they were unrelated.

Coverage includes source/derivative subscriptions, all fault mappings, malformed metadata, saga start/duplicate/completion/failure behavior, three real Courier compensation paths against SQLite, prior-status restoration, successful/failed audio workflows, fractional duration/output isolation, cleanup repetition/confinement/cancellation, selective intent compensation, legacy null columns, old delete arguments, workspace configuration, atomic expiration and partial-upload cleanup. Linux subprocess tests exercise cancellation and timeout while stdin copying is blocked. The RabbitMQ test exercises production registrations, the EF bus/consumer outbox, persisted sagas, real image processing/storage, transient retry, terminal failure and actual processed-folder deletion.

Evidence remains in ignored local artifacts:

- `artifacts/QueueBuild.log`: final Windows build and advisory warnings.
- `artifacts/TestResults/Linux/`: full working-tree suite TRX files/logs.
- `artifacts/TestResults/Final/`: final complete Linux build, 61/61 Infrastructure results and the working-tree Application run (252 tests, six playback failures).
- `artifacts/TestResults/PlaybackComparison/`: isolated comparison build and passing Application/API results.
- `artifacts/Queue/`: the exact container scripts and comparison compiler-input/target files.

## Remaining work and verification limits

- Q20: operation/version correlation is still needed to order distinct concurrent updates and protect effects outside the inbox window. That requires coordinated contracts and persistence; it was not silently bolted onto existing messages.
- Q21: legacy columns and failed-saga retention remain. Their removal/cleanup needs an additive rollout and an explicit retention policy.
- Q22: ImageSharp's existing vulnerability advisories remain. A dedicated supported-version migration and image regression pass is recommended before treating the overall backend as fully production-ready.
- Q28: the current deployment uses one worker. All local-file activities must see the same filesystem/path when scaling; independent worker disks are unsupported.
- Process crashes between S3 effects and database acknowledgement can still leave orphans. Neither the outbox nor best-effort compensation creates a distributed transaction with S3.
- Actual ffmpeg codec/output quality was not tested: workflow tests use a fake transcoder, and process-lifetime tests use an executable fake process. Worker OTLP export wiring was built and existing configuration verified; exporter delivery was not exercised.
- Graceful host start/stop and low-level process cancellation were executed. Abrupt broker/process crashes, in-flight host-stop redelivery, multi-worker disk sharing and rolling mixed-version deployment were not fault-injected.
- No deployment, obsolete-queue removal, production migration or external-data repair was performed. The rollout and dependency follow-ups remain operational work, not completed changes.

## Files created, modified, moved and deleted

The following inventory is generated from the final working tree. It excludes the pre-existing user edit in PlayBackService and local ignored test artifacts.

| File | Change | Responsibility/result |
| --- | --- | --- |
| `Core/Musify.Application/Albums/CreateAlbum.cs` | Modified | Create Album |
| `Core/Musify.Application/Albums/UpdateAlbum.cs` | Modified | Update Album |
| `Core/Musify.Application/PlayLists/CreatePlayList.cs` | Modified | Create Play List |
| `Core/Musify.Application/PlayLists/DeletePlayList.cs` | Modified | Delete Play List |
| `Core/Musify.Application/PlayLists/UpdatePlayList.cs` | Modified | Update Play List |
| `Core/Musify.Application/Tracks/CreateTrack.cs` | Modified | Create Track |
| `Core/Musify.Application/Tracks/DeleteTrack.cs` | Modified | Delete Track |
| `Core/Musify.Application/Tracks/UpdateTrack.cs` | Modified | Update Track |
| `Core/Musify.Infrastructure/Configuration/WorkerConfiguration.cs` | Modified | Configuration, defaults and registration: Worker Configuration |
| `Core/Musify.Infrastructure/Configuration/WorkerRoutes.cs` | Created | Configuration, defaults and registration: Worker Routes |
| `Core/Musify.Infrastructure/Infrastructure.csproj` | Modified | Queue refactoring support |
| `Core/Musify.Infrastructure/Jobs/TemporalUploadsCleanupJob.cs` | Modified | Scheduled/hosted work: Temporal Uploads Cleanup Job |
| `Core/Musify.Infrastructure/Jobs/UploadIntentExpirationJob.cs` | Modified | Scheduled/hosted work: Upload Intent Expiration Job |
| `Core/Musify.Infrastructure/MassTransit/Activities/Audio/GenerateAudioWorkflowPathsActivity.cs` | Modified | Workflow step: Generate Audio Workflow Paths |
| `Core/Musify.Infrastructure/MassTransit/Activities/Audio/TranscodeAudioActivity.cs` | Modified | Workflow step: Transcode Audio |
| `Core/Musify.Infrastructure/MassTransit/Activities/Audio/UpdateTrackAudioActivity.cs` | Modified | Workflow step: Update Track Audio |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/CopyFileInBucketActivity.cs` | Modified | Workflow step: Copy File In Bucket |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/DownloadFileFromBucketActivity.cs` | Modified | Workflow step: Download File From Bucket |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/DownloadFileFromUrlActivity.cs` | Modified | Workflow step: Download File From Url |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/RemoveFileFromBucketActivity.cs` | Modified | Workflow step: Remove File From Bucket |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/TransferFilesToBucketActivity.cs` | Modified | Workflow step: Transfer Files To Bucket |
| `Core/Musify.Infrastructure/MassTransit/Activities/Files/UploadFileToBucketActivity.cs` | Modified | Workflow step: Upload File To Bucket |
| `Core/Musify.Infrastructure/MassTransit/Activities/Pictures/GeneratePictureWorkflowPathsActivity.cs` | Modified | Workflow step: Generate Picture Workflow Paths |
| `Core/Musify.Infrastructure/MassTransit/Activities/Pictures/ResizePictureActivity.cs` | Modified | Workflow step: Resize Picture |
| `Core/Musify.Infrastructure/MassTransit/Activities/Pictures/UpdateAlbumPictureActivity.cs` | Modified | Workflow step: Update Album Picture |
| `Core/Musify.Infrastructure/MassTransit/Activities/Pictures/UpdatePlayListPictureActivity.cs` | Modified | Workflow step: Update Play List Picture |
| `Core/Musify.Infrastructure/MassTransit/Activities/Pictures/UpdateTrackPictureActivity.cs` | Modified | Workflow step: Update Track Picture |
| `Core/Musify.Infrastructure/MassTransit/Activities/Tracks/MarkTrackAsFailedActivity.cs` | Modified | Workflow step: Mark Track As Failed |
| `Core/Musify.Infrastructure/MassTransit/Activities/UploadIntents/ConsumeUploadIntentsActivity.cs` | Modified | Workflow step: Consume Upload Intents |
| `Core/Musify.Infrastructure/MassTransit/Arguments/RemoveFileFromBucketArguments.cs` | Modified | Courier wire input: Remove File From Bucket |
| `Core/Musify.Infrastructure/MassTransit/Consumers/AlbumProcessingFailedConsumer.cs` | Modified | Message handling: Album Processing Failed |
| `Core/Musify.Infrastructure/MassTransit/Consumers/CreateAlbumConsumer.cs` | Deleted | Message handling: Create Album |
| `Core/Musify.Infrastructure/MassTransit/Consumers/CreatePlayListConsumer.cs` | Deleted | Message handling: Create Play List |
| `Core/Musify.Infrastructure/MassTransit/Consumers/CreateTrackConsumer.cs` | Deleted | Message handling: Create Track |
| `Core/Musify.Infrastructure/MassTransit/Consumers/DeletePlayListConsumer.cs` | Modified | Message handling: Delete Play List |
| `Core/Musify.Infrastructure/MassTransit/Consumers/DeleteTrackConsumer.cs` | Modified | Message handling: Delete Track |
| `Core/Musify.Infrastructure/MassTransit/Consumers/EndpointHelper.cs` | Moved to RoutingSlip/EndpointHelper.cs | Message handling: Endpoint Helper |
| `Core/Musify.Infrastructure/MassTransit/Consumers/PlayListProcessingFailedConsumer.cs` | Modified | Message handling: Play List Processing Failed |
| `Core/Musify.Infrastructure/MassTransit/Consumers/ProcessingSlipFaultConsumer.cs` | Modified | Message handling: Processing Slip Fault |
| `Core/Musify.Infrastructure/MassTransit/Consumers/RoutingSlipCleanUpConsumer.cs` | Modified | Message handling: Routing Slip Clean Up |
| `Core/Musify.Infrastructure/MassTransit/Consumers/TrackProcessingFailedConsumer.cs` | Modified | Message handling: Track Processing Failed |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdateAlbumPictureConsumer.cs` | Modified | Message handling: Update Album Picture |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdateAlbumPictureSourceConsumer.cs` | Modified | Message handling: Update Album Picture Source |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdatePlayListPictureConsumer.cs` | Modified | Message handling: Update Play List Picture |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdatePlayListPictureSourceConsumer.cs` | Modified | Message handling: Update Play List Picture Source |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdateTrackAudioConsumer.cs` | Modified | Message handling: Update Track Audio |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdateTrackPictureConsumer.cs` | Modified | Message handling: Update Track Picture |
| `Core/Musify.Infrastructure/MassTransit/Consumers/UpdateTrackPictureSourceConsumer.cs` | Modified | Message handling: Update Track Picture Source |
| `Core/Musify.Infrastructure/MassTransit/DependencyInjection/MassTransitDependencyInjection.Options.cs` | Deleted | Mass Transit Dependency Injection.Options |
| `Core/Musify.Infrastructure/MassTransit/DependencyInjection/MassTransitDependencyInjection.Registration.cs` | Modified | Mass Transit Dependency Injection.Registration |
| `Core/Musify.Infrastructure/MassTransit/DependencyInjection/MassTransitDependencyInjection.cs` | Modified | Mass Transit Dependency Injection |
| `Core/Musify.Infrastructure/MassTransit/Logs/GeneratePictureWorkflowPathsLog.cs` | Deleted | Compensation wire data: Generate Picture Workflow Paths |
| `Core/Musify.Infrastructure/MassTransit/Logs/UpdateTrackAudioLog.cs` | Modified | Compensation wire data: Update Track Audio |
| `Core/Musify.Infrastructure/MassTransit/Logs/UpdateTrackPictureLog.cs` | Modified | Compensation wire data: Update Track Picture |
| `Core/Musify.Infrastructure/MassTransit/MassTransitEventBus.cs` | Modified | Mass Transit Event Bus |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/AlbumPictureSourceRoutingSlipBuilder.cs` | Modified | Constructs ordered Album Picture Source workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/AudioWorkflowRoutingSlipBuilder.cs` | Modified | Constructs ordered Audio Workflow workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/CreateTrackRoutingSlipBuilder.cs` | Modified | Constructs ordered Create Track workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/DeletePlayListRoutingSlipBuilder.cs` | Modified | Constructs ordered Delete Play List workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/DeleteTrackRoutingSlipBuilder.cs` | Modified | Constructs ordered Delete Track workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/PictureWorkflowRoutingSlipBuilder.cs` | Modified | Constructs ordered Picture Workflow workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/PlayListPictureSourceRoutingSlipBuilder.cs` | Modified | Constructs ordered Play List Picture Source workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/Builders/TrackPictureSourceRoutingSlipBuilder.cs` | Modified | Constructs ordered Track Picture Source workflow |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/EndpointHelper.cs` | Moved from Consumers/EndpointHelper.cs | Endpoint Helper |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/ProcessingWorkflowKind.cs` | Created | Processing Workflow Kind |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/RoutingSlipBuilderFactory.cs` | Created | Routing Slip Builder Factory |
| `Core/Musify.Infrastructure/MassTransit/RoutingSlip/RoutingSlipVariableNames.cs` | Modified | Routing Slip Variable Names |
| `Core/Musify.Infrastructure/MassTransit/Sagas/AlbumProcessingStateMachine.cs` | Modified | Saga transitions and creation dispatch: Album Processing State Machine |
| `Core/Musify.Infrastructure/MassTransit/Sagas/PlayListProcessingStateMachine.cs` | Modified | Saga transitions and creation dispatch: Play List Processing State Machine |
| `Core/Musify.Infrastructure/MassTransit/Sagas/TrackProcessingStateMachine.cs` | Modified | Saga transitions and creation dispatch: Track Processing State Machine |
| `Core/Musify.Infrastructure/Services/AudioTranscoderService.cs` | Modified | Audio Transcoder Service |
| `Core/Musify.Infrastructure/Services/ServicesDependencyInjection.cs` | Modified | Services Dependency Injection |
| `Core/Musify.Infrastructure/Services/StorageService.cs` | Modified | Storage Service |
| `docs/media-processing.md` | Modified | Review, verification or operational documentation |
| `docs/message-queue-refactoring-report.md` | Created | Review, verification or operational documentation |
| `docs/message-queue-review.md` | Created | Review, verification or operational documentation |
| `docs/README.md` | Modified | Documentation index |
| `Hosts/Musify.Worker/Program.cs` | Modified | Program |
| `Tests/Musify.Application.Tests/Albums/CreateAlbumCancellationTests.cs` | Created | Cancels publication at the application boundary and verifies that no album is persisted |
| `Tests/Musify.Infrastructure.Tests/Infrastructure.Tests.csproj` | Modified | Verification: Infrastructure. |
| `Tests/Musify.Infrastructure.Tests/Messaging/AudioWorkflowTests.cs` | Created | Verification: Audio Workflow |
| `Tests/Musify.Infrastructure.Tests/Messaging/PictureActivityTests.cs` | Created | Verification: Picture Activity |
| `Tests/Musify.Infrastructure.Tests/Messaging/ProcessingSagaTests.cs` | Created | Verification: Processing Saga |
| `Tests/Musify.Infrastructure.Tests/Messaging/ProcessingSlipFaultConsumerTests.cs` | Created | Verification: Processing Slip Fault Consumer |
| `Tests/Musify.Infrastructure.Tests/Messaging/RabbitMqProcessingTests.cs` | Created | Verification: Rabbit Mq Processing |
| `Tests/Musify.Infrastructure.Tests/Messaging/RoutingSlipBuilderTests.cs` | Created | Verification: Routing Slip Builder |
| `Tests/Musify.Infrastructure.Tests/Messaging/RoutingSlipCleanupTests.cs` | Created | Verification: Routing Slip Cleanup |
| `Tests/Musify.Infrastructure.Tests/Messaging/UploadIntentActivityTests.cs` | Created | Verification: Upload Intent Activity |
| `Tests/Musify.Infrastructure.Tests/Messaging/UploadIntentExpirationTests.cs` | Created | Verification: Upload Intent Expiration |
| `Tests/Musify.Infrastructure.Tests/Messaging/WorkerConfigurationTests.cs` | Created | Verification: Worker Configuration |
| `Tests/Musify.Infrastructure.Tests/Services/AudioTranscoderLifecycleTests.cs` | Created | Verification: Audio Transcoder Lifecycle |
| `Tests/Musify.Infrastructure.Tests/Services/StorageTransferFailureTests.cs` | Created | Verification: Storage Transfer Failure |

No deployment or SharedServices files changed. Local ignored test scripts/results are listed as evidence above, not source changes.
