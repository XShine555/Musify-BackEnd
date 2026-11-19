# Musify Backend

The independent .NET backend for Musify. It owns the REST API, background
worker, streaming gateway, persistence, EF Core migrations, and backend tests.
WebApp and Deploy are separate repositories; shared PostgreSQL, Zitadel,
SeaweedFS, RabbitMQ, and Jaeger are owned by SharedServices.

## Structure

- `Core/`: Domain, Application, and Infrastructure.
- `Hosts/`: API, Worker, and StreamingGateway.
- `Tests/`: xUnit projects for the hosts and core layers.
- `docs/`: architecture, authentication, storage, streaming, media processing,
  and development guidance.

The solution and central .NET configuration are kept at this repository root.
Docker build contexts must also use this root.

## Build and test

Requires the .NET 10 SDK. Run from the repository root:

```sh
dotnet restore BackEnd.slnx
dotnet build BackEnd.slnx --no-restore -c Release
dotnet test BackEnd.slnx --no-build -c Release
```

See [backend documentation](docs/README.md) for project responsibilities and
local development details. See [AGENTS.md](AGENTS.md) for repository rules.
