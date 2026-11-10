# Backend documentation

Musify is a music streaming backend: upload tracks, process them (transcode
the audio to `.m4a`, generate thumbnails), organize them into playlists, and
stream them without the bytes ever passing through the API.

This folder documents the Backend repository: its architecture, API, storage,
streaming, media processing, and development workflow.

Repository development rules live in [AGENTS.md](../AGENTS.md). The
user-facing conversation language rule is documented separately in
[CHAT.md](../CHAT.md).

## Index

- [Architecture.md](Architecture.md): overview, components, how they fit together, and the main flows.
- [PlayBackFingerprints.md](PlayBackFingerprints.md): canonical command fingerprint format, retry identity, and fixed hash fixtures.
- [Projects.md](Projects.md): what each project/solution is and what it's for.
- [Authentication.md](Authentication.md): Zitadel (OIDC), JWT validation, user provisioning/sync.
- [Storage.md](Storage.md): SeaweedFS (S3), key layout, presigned URLs, what's public vs. private.
- [Streaming.md](Streaming.md): audio streaming (`.m4a` over HTTP range) with stream tickets (RS256) and the reverse proxy (StreamingGateway).
- [MediaProcessing.md](MediaProcessing.md): the worker and its MassTransit workflows (audio transcoding, thumbnails).
- [MessageQueueReview.md](MessageQueueReview.md): investigated queue architecture, complete findings, file inventory and completed refactoring plan.
- [MessageQueueRefactoringReport.md](MessageQueueRefactoringReport.md): implemented changes, verification evidence, rollout requirements and remaining limitations.
- [EnumValidationReview.md](EnumValidationReview.md): decisions and verification for removing redundant enum validation while retaining input-boundary checks.
- [Development.md](Development.md): running everything locally, containers, ports, commands.
- Deployment is owned by the independent Deploy repository. Use its README for Compose, release, and production operations.

Planning documents are kept locally in `Plans/` and excluded from version control. This index lists the current project documentation.

## Component map (high level)

```
                 ┌─────────────────────────────────────────────┐
   Client   ───► │ Musify.Api (:5111)  REST API + issues tickets│
                 └─────────────────────────────────────────────┘
                        │ EF Core          │ presigned (uploads)   │ MassTransit (events)
                        ▼                  ▼                       ▼
                 PostgreSQL          SeaweedFS S3 (:8333)     RabbitMQ ──► Worker (processes)
                 (metadata)          (objects)                            audio→.m4a, images
                                          ▲
   Client   ───► StreamingGateway (:8081) ┘   serves .m4a audio (validates ticket, proxies to the filer)

   Login: Client ◄──► Zitadel (:8080, OIDC)   →  Musify.Api validates the JWT
```

PostgreSQL, Zitadel, SeaweedFS and RabbitMQ are not run by this repository.
They're shared infrastructure, provided by the separate `SharedServices`
repository, that this stack connects to the same way any other project
does.

## Stack

- **.NET 10**, C#. Minimal APIs (`Musify.Api`), Worker Service (`Musify.Worker`), ASP.NET + YARP (`Musify.StreamingGateway`).
- **CQRS** with [Mediator] (source generator) and results via **ErrorOr**.
- **EF Core 10** + **PostgreSQL** (metadata).
- **MassTransit 8** + **RabbitMQ** (async processing with routing slips/sagas).
- **SeaweedFS** (S3-compatible object storage, via AWSSDK.S3).
- **ffmpeg** (audio transcoding to AAC/`.m4a`), **SixLabors.ImageSharp** (thumbnails).
- **Zitadel** (OIDC/OAuth2) for identity.

## Backend layout

The solution is rooted at this repository's `Musify.slnx`. `Core/` contains
Domain, Application, and Infrastructure; `Hosts/` contains the API, worker,
and streaming gateway; `Tests/` contains the corresponding test projects.
Docker build contexts use the Backend repository root so shared NuGet and
MSBuild configuration remain available.

The WebApp and Deploy are independent repositories. PostgreSQL, Zitadel,
SeaweedFS, RabbitMQ, and Jaeger are owned by the separate SharedServices
repository and are not part of Backend.
