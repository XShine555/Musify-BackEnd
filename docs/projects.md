# Projects

The solution `BackEnd.slnx` has three folders. WebApp and Deploy are independent repositories.

## Core

- **Domain**: entities and value objects. No dependencies.
- **Application**: use cases (CQRS with the mediator), the interfaces Infrastructure implements (`Contracts/`), typed and validated configuration (`Configuration/`) and shared helpers.
- **Infrastructure**: EF Core persistence and migrations, storage (S3), transcoding, pictures, stream tickets, MassTransit consumers and routing slips, and background jobs.

Business logic only knows interfaces, so the API and the worker share it.

## Hosts

- **Musify.Api** (`:5111`): the public REST API. JWT Bearer against Zitadel, presigned upload URLs and stream tickets, OpenAPI with Scalar. CORS is open only in Development.
- **Musify.StreamingGateway** (`:8081`): validates stream tickets and proxies audio from the SeaweedFS filer. Separate so it scales with byte traffic and SeaweedFS stays private. See [streaming.md](streaming.md).
- **Musify.Worker**: processes MassTransit events (transcoding, thumbnails, file transfers) and runs the cleanup jobs. See [media-processing.md](media-processing.md).

## Tests

One xUnit project per production project. `Application.Tests` uses in-memory SQLite. `Infrastructure.Tests` and `Api.Tests` use Testcontainers (real Postgres and SeaweedFS) and need Docker. See [development.md](development.md#tests).
