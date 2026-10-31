# Backend repository rules

These rules apply to the entire Backend repository.

For user-facing conversation language, follow [CHAT.md](CHAT.md). This file
defines repository and implementation rules.

## Language and technical text

- Write all repository documentation, code comments, error messages, log
  messages, and other technical text in English. An explicitly requested
  exception may use another language.

## Code quality and maintainability

- Make required data non-nullable by default. Do not make a field nullable or
  optional merely because a different operation does not use it.
- Model distinct operations with specific typed payloads or discriminated unions;
  keep only genuinely shared metadata in a common envelope. Avoid generic
  request records containing many mutually exclusive nullable fields.
- Use null only for meaningful absence in the domain or lifecycle, such as a
  missing related entity, an unsuccessful lookup, or no current queue entry.
  Document the meaning when it is not obvious.
- Do not replace null with empty IDs, empty strings, fake objects, arbitrary
  defaults, or null-forgiving assertions. An empty collection is valid only when
  it represents a real empty result; it is not a substitute for required input.
- For partial changes, distinguish unchanged from explicitly cleared using a
  specific change/operation model. Reject missing or null required input at the
  boundary and update generated client contracts when the model changes.

- Separate validation, data access, transformations, state changes, transport, and
  presentation into readable logical blocks and focused methods or modules.
- Write one statement per line. Use a single-line `if` without an `else` when
  its body is exactly one statement that fits on one line; use a block when the
  body has multiple statements or needs multiple lines. Keep loops and
  multi-branch conditionals in explicit blocks. Do not hide branching in nested
  conditional expressions. Use blank lines between distinct steps.
- Give boolean parameters descriptive names that communicate their meaning.
  At call sites, use a named argument whenever passing a boolean value so the
  meaning of `true` or `false` is clear.
- Keep one top-level class per file, named after that class. In C#, independently
  meaningful records, DTOs, interfaces, and enums also belong in their own named
  files. Do not collect unrelated types in generic Contracts or Models files.
- Multiple types in one file require a strong, concrete cohesion reason. A
  command or query with its single handler is an accepted example. A private
  implementation type or test double may stay with its sole consumer only when
  it has no independent responsibility. Explain other exceptions in a concise
  comment or architecture document; small size or shared feature membership is
  not sufficient justification.
- Keep small, consumer-specific TypeScript data shapes and Svelte prop types
  beside their consumer; this does not justify multiple independent classes.
  Generated contracts and framework-required partial classes follow their
  generator or framework layout and must not be split manually.
- Review both file boundaries and method responsibilities before completing a
  change. Refactor violations in the touched feature instead of repeating them;
  avoid unrelated repository-wide rewrites or abstractions that only forward calls.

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

- Model finite, application-defined sets (operation types, states, modes, sources,
  placements and other discriminators) with enums, not strings or string
  constants. Use a separate enum for each concept, in its own named file.
- Compare values and null explicitly with == and !=, combining conditions with
  && and ||. Do not use is, is not, or value/type patterns in handwritten
  conditionals; use explicit comparisons, casts or type APIs as appropriate.
- Dispatch enum values with explicit enum members rather than string literals.
  Validate external enum input, including undefined numeric values and invalid
  defaults. Preserve existing wire and persistence contracts when introducing
  enums; update OpenAPI and regenerate affected client types.
- Follow [CSharpConventions.md](Docs/CSharpConventions.md) for examples and the
  required review checks. These rules apply to production code and tests;
  generated files retain their generator's conventions.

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
- Apply Clean Architecture and CQRS to backend features. Model each application use case as a command or query handled through the established mediator pattern; keep domain and application rules independent of delivery mechanisms and external technologies.
- Keep web-layer types and dependencies (for example, ASP.NET Core, HTTP context, controllers, routes, and HTTP-specific models) out of Domain, Application, and Infrastructure. Web concerns belong in the appropriate Host. Allow an exception only when a concrete architectural need justifies it, and document the reason and boundary in the architecture documentation.
- Organize Application code by business feature, following neighboring features
  such as Tracks and PlayLists. Keep command/query use-case files and their
  handlers at the feature root. Group response contracts under Responses.
- When a feature needs supporting state/context/value models or reusable
  behavior, group them under Models and Services respectively. PlayBack follows
  this layout. Create only folders with an actual responsibility; do not add
  empty scaffolding, one folder per class, or catch-all directories.
- One type per file does not mean every file belongs in a flat feature root.
  Keep related responsibilities together and make namespaces match their folder
  hierarchy. Update imports, dependency registration and architecture docs when
  reorganizing a feature; preserve public API and persistence contracts.
- Keep feature-specific helpers inside their feature. Use application-wide
  Contracts and Services only for responsibilities shared across features.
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
