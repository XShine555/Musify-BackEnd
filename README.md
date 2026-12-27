# Musify Backend

The independent .NET backend for Musify. It owns the REST API, background
worker, streaming gateway, persistence, EF Core migrations, and backend tests.
WebApp and Deploy are separate repositories; shared PostgreSQL, Zitadel,
SeaweedFS, RabbitMQ, and Jaeger are owned by VPS Services.

## Structure

- `Core/`: Domain, Application, and Infrastructure.
- `Hosts/`: API, Worker, and StreamingGateway.
- `Tests/`: xUnit projects for the hosts and core layers.
- `docs/`: architecture, authentication, storage, streaming, media processing,
  and development guidance.

The solution and central .NET configuration are kept at this repository root.
Docker build contexts must also use this root. The images in `docker/` run as the
base image's non-root user (`$APP_UID`, 1654), so they can write only under
`/tmp` and their home folder, and a mounted secret must be readable by that user.

## Build and test

Requires the .NET 11 SDK. Run from the repository root:

```sh
dotnet restore BackEnd.slnx
dotnet build BackEnd.slnx --no-restore -c Release
dotnet test BackEnd.slnx --no-build -c Release
```

## Documentation

| Topic | File |
|---|---|
| Overview and main flows | [docs/architecture.md](docs/architecture.md) |
| What each project is for | [docs/projects.md](docs/projects.md) |
| Running everything locally | [docs/development.md](docs/development.md) |
| Sign-in and JWT validation | [docs/authentication.md](docs/authentication.md) |
| Co-authors and invitations | [docs/co-authors.md](docs/co-authors.md) |
| Notifications | [docs/notifications.md](docs/notifications.md) |
| Storage and presigned URLs | [docs/storage.md](docs/storage.md) |
| Streaming and stream tickets | [docs/streaming.md](docs/streaming.md) |
| Worker and media processing | [docs/media-processing.md](docs/media-processing.md) |
| Everything else | [docs/README.md](docs/README.md) |
| Repository rules | [AGENTS.md](AGENTS.md) |
