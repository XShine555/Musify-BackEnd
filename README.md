# Musify Backend

The independent .NET backend for Musify. It owns the REST API, background
worker, streaming gateway, persistence, EF Core migrations, and backend tests.
WebApp and Deploy are separate repositories; shared PostgreSQL, Zitadel,
SeaweedFS, RabbitMQ, and Jaeger are owned by SharedServices.

## Structure

- `Core/`: Domain, Application, and Infrastructure.
- `Hosts/`: API, Worker, and StreamingGateway.
- `Tests/`: xUnit projects for the hosts and core layers.
- `Docs/`: architecture, authentication, storage, streaming, media processing,
  and development guidance.

The solution and central .NET configuration are kept at this repository root.
Docker build contexts must also use this root.

## Build and test

Requires the .NET 10 SDK. Run from the repository root:

```sh
dotnet restore Musify.slnx
dotnet build Musify.slnx --no-restore -c Release
dotnet test Musify.slnx --no-build -c Release
```

See [backend documentation](Docs/README.md) for project responsibilities and
local development details. See [AGENTS.md](AGENTS.md) for repository rules.

## Verification

Run `bash Scripts/verify.sh` from the repository root before finishing a change. Gitea Actions runs the same script on every push to `master` and on pull requests (`.gitea/workflows/ci.yml`; the Standards sync check needs the `MUSIFY_IC_STANDARDS_TOKEN` secret). See `AGENTS.md` for the list of steps.
