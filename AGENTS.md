# Backend repository rules

These rules apply to the entire Backend repository.

For user-facing conversation language, follow [CHAT.md](CHAT.md). This file
defines repository and implementation rules.

## Language and technical text

- Write all repository documentation, code comments, error messages, log
  messages, and other technical text in English. An explicitly requested
  exception may use another language.

## Code quality and maintainability

- Keep code clean, readable, maintainable, and consistently formatted. Separate
  statements and logical blocks so their control flow and purpose are clear.
- Organize code into files and components with well-defined responsibilities.
  Apply the Single Responsibility Principle; avoid classes and methods that
  take on unrelated responsibilities.
- Prefer clear, maintainable solutions over quick workarounds. Avoid unnecessary
  duplication and unjustified complexity.
- Use descriptive names for variables, methods, classes, and properties.
- Add comments only when they explain relevant information that is not clear
  from the code itself.

## C# and route conventions

- Follow official C# naming and style conventions except for the explicit
  project rules in this section.
- Declare namespaces with traditional brace-delimited syntax. Do not use
  file-scoped namespace declarations.
- Omit `private` when it is redundant for a member whose default visibility is
  private. Use access modifiers when they are needed to express the intended
  visibility; do not add redundant modifiers for style alone.
- Use PascalCase consistently for routes and every route segment. Preserve API
  compatibility when changing existing routes; provide a migration or
  compatibility path for any unavoidable breaking change.
- Keep one consistent style across the repository. Introduce a different
  pattern only when there is a clear technical reason and document that reason.

## Scope and boundaries

- Own the REST API, background worker, streaming gateway, persistence, domain and application logic, migrations, and backend tests.
- Keep the web client and deployment environment configuration outside this repository.
- For changes affecting runtime configuration, containers, or deployment
  contracts, follow the shared policy in [Deploy/AGENTS.md](../Deploy/AGENTS.md).
- Treat the generated OpenAPI document as the contract consumed by clients. Prefer backward-compatible API changes; coordinate breaking changes with client releases.
- Keep credentials and deployment-only values out of source control. Read runtime configuration through the existing .NET configuration system.

## Architecture and dependencies

- Preserve the existing Domain, Application, Infrastructure, Hosts, and Tests boundaries.
- Keep dependency direction inward: Domain has no infrastructure dependency; Application depends on domain contracts; Infrastructure implements external concerns; Hosts compose the application.
- Keep shared NuGet versions in `Directory.Packages.props` and shared build settings in `Directory.Build.props`.
- Add a project to `Musify.slnx` and the appropriate architecture folder when introducing a project.
- Keep Docker build contexts at the repository root so the central build files and all project files remain available to restore.

## Database and asynchronous processing

- Include schema changes as EF Core migrations and review their production rollout order.
- Prefer additive, backward-compatible database changes when old and new application versions may overlap during deployment.
- Keep message contracts and retry/idempotency behavior compatible with the existing MassTransit workflows.
- Do not make the API or worker depend on a frontend build or checkout.

## Verification and documentation

- For backend code changes, restore and build `Musify.slnx`, then run its relevant test projects.
- Update OpenAPI and operational documentation when routes, configuration, migrations, ports, or health behavior change.
- Document required runtime configuration without including real credentials.
