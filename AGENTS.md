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

- Follow [Microsoft's C# identifier naming conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/identifier-names)
  except for the explicit project rules in this section. Use `_camelCase` for
  private or internal fields. Use `PascalCase`
  for constants, types, methods, properties, events, and enum members, and
  `camelCase` for parameters and local variables. Keep properties in `PascalCase`;
  the underscore prefix is for fields, not properties.
- Apply these naming rules to new and touched handwritten C# code, including
  tests. Do not rename unrelated code or generated files as part of a focused
  change.
- Declare namespaces with traditional brace-delimited syntax. Do not use
  file-scoped namespace declarations.
- Do not use tuples such as `(string Name, int Count)` for parameters, return
  values, fields, or collection elements. Use a `record`, or a `private` nested
  record when only one type needs it, so the values have a name and a type that
  can evolve.
- Avoid `async void`: an exception thrown from it cannot be awaited or caught by
  the caller and can crash the process. Return `Task` or `ValueTask` instead.
  Use `async void` only when the signature leaves no choice, such as a
  framework event handler, and then catch and report every exception inside it.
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
- When a change affects the OpenAPI contract, regenerate the affected client types and list any breaking change in the commit message.
- Keep credentials and deployment-only values out of source control. Read runtime configuration through the existing .NET configuration system.
- Never commit secrets, signing keys (for example the RS256 stream-ticket keys), `.env` files or real connection strings. Use placeholders in samples and documentation.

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
- Use one migration per logical schema change. Never edit a migration that has already been applied or merged; add a new one. Check that `Down` reverts the change.
- Prefer additive, backward-compatible database changes when old and new application versions may overlap during deployment.
- Keep message contracts and retry/idempotency behavior compatible with the existing MassTransit workflows.
- Do not make the API or worker depend on a frontend build or checkout.

## Verification and documentation

- For backend code changes, restore and build `Musify.slnx`, then run its relevant test projects.
- Update OpenAPI and operational documentation when routes, configuration, migrations, ports, or health behavior change.
- Document required runtime configuration without including real credentials.

## Established code patterns

These describe how the existing code is written. Follow them in new code, and
match the neighboring feature when a case is not covered. Where the code and
the rules above disagree, the rules above win for new and touched code.

### Solution layout

- `Core/Musify.Domain`: entities under `Entities/<Area>` and value objects and
  enums under `ValueObjects`. It has no project references.
- `Core/Musify.Application`: use cases by feature (Albums, Likes, Mixes,
  PlayBack, PlayLists, Tracks, Users and others), plus `Contracts` (ports),
  `Configuration`, `Events`, `Services` and `Shared`.
- `Core/Musify.Infrastructure`: `Persistence` (EF Core and migrations),
  `MassTransit` (consumers, sagas, routing-slip activities), `Services`
  (storage, pictures, audio transcoding, stream tickets), `Jobs`,
  `Configuration` and `Observability`.
- `Hosts/Musify.Api`, `Hosts/Musify.Worker` and `Hosts/Musify.StreamingGateway`
  compose the layers. Each is a thin entry point.
- Tests live in `Tests/Musify.<Project>.Tests`, one project per production
  project.

### Application use cases (CQRS)

- A use case is one file named after the operation (`ChangePlayList.cs`,
  `GetTrackById.cs`). It holds the command or query record and its single
  handler, named `<Operation>Command`/`<Operation>Query` and
  `<Operation>CommandHandler`/`<Operation>QueryHandler`.
- Commands implement `ICommand<ErrorOr<T>>`, queries `IQuery<ErrorOr<T>>`, and
  handlers `ICommandHandler`/`IQueryHandler` from the Mediator library.
  `Handle` returns `ValueTask<ErrorOr<T>>`.
- Handlers use primary-constructor injection. They depend on Application
  contracts (`IDatabase`, `IEventBus`, `IStorageService` and similar) and on
  validated configuration classes, never on Infrastructure types.
- Expected failures are returned as `ErrorOr` errors, not thrown:
  `Error.NotFound()`, `Error.Unauthorized()`, `Error.Forbidden()`,
  `Error.Conflict()`, `Error.Validation()` and `Error.Failure(description: ...)`.
  The order is: load, check existence, check ownership, apply changes, save.
- Wrap `SaveChangesAsync` and event publishing in
  `try`/`catch (Exception exception) when (!cancellationToken.IsCancellationRequested)`.
  Log the exception and return `Error.Failure(...)`.
- Log with structured templates (`"Playlist {PlayListId} not found"`), never
  string interpolation. Use `LogInformation` for expected outcomes,
  `LogWarning` for authorization failures and `LogError` for exceptions.
- Query read-only data with `AsNoTracking()` and project to responses. Handlers
  return Application response records (`<Name>ApplicationResponse`, in
  `Responses`) that expose `FromEntity` factories. Collections use
  `PaginatedResponse<T>`.
- Reusable behavior shared by several handlers of a feature lives in that
  feature's `Services`. Cross-feature behavior (for example
  `UploadIntentValidator`) lives in the application-wide `Services`.
- Pass `CancellationToken` through every asynchronous call.

### Domain and persistence

- Entities are plain classes with `[Table]`, `[Key]`, `[Required]` and
  `[MaxLength]` data annotations. Required members use `required`, ids default
  to `Guid.NewGuid()` and timestamps are UTC. Auditable entities implement
  `IAuditable`, which `AuditableEntityInterceptor` fills in.
- Closed sets are enums in `ValueObjects` (`LifeCycleStatus`,
  `PlaylistVisibility`, `ProcessingStatus`, `UploadIntentStatus` and others).
  Entities soft-delete through `LifeCycleStatus`.
- Fluent mapping that annotations cannot express (owned types such as
  `Pictures` and `Audio`, composite keys, indexes, relationships) lives in
  `Database.OnModelCreating`. `Database` implements the Application `IDatabase`
  port and is registered scoped through `AddDatabase`.
- Every schema change is a migration in
  `Core/Musify.Infrastructure/Persistence/Migrations`.
- Bulk state changes use `ExecuteUpdateAsync` (and `ExecuteDeleteAsync` where rows are removed).

### Configuration

- Each configuration is a class with a `public const string SectionName`,
  data-annotation validation (`[Required]`, `[Range]`) and safe defaults.
  Configuration classes may expose computed path builders, built with
  `StorageKey.Combine`.
- Register them with `AddValidatedOptions<T>` (Application) or
  `AddOptionsWithValidateOnStart<T>().Bind(GetRequiredSection(...)).ValidateDataAnnotations()`
  (Infrastructure and the Gateway), then expose the bound value as a singleton.
  Consumers inject the class itself, not `IOptions<T>`.
- Each Infrastructure area exposes one `Add<Area>` extension on
  `IServiceCollection` in a `*DependencyInjection.cs` or `*Extensions.cs` file.
  Hosts only call those extensions.

### HTTP layer (`Hosts/Musify.Api`)

- One static `<Feature>Endpoints` class per feature with a
  `Map<Feature>Endpoints(this IEndpointRouteBuilder app)` method, registered in
  `Program.cs`. It creates `app.MapGroup("/route").WithTags("Feature")`.
- Each route sets `.WithName`, `.WithSummary` (Title Case sentence ending in a
  period) and `.Produces...` for every status code it can return, including
  `ProducesValidationProblem()` and `401`/`404` where they apply. Mutating
  routes call `.RequireAuthorization()`.
- Handlers are `private static async Task<IResult>` methods in the same class.
  They take `IMediator`, `CurrentUser`, route and query values and the
  `CancellationToken`, then send one command or query and return
  `result.ToHttpResult()`, `ToHttpResult(mapper)` or `ToCreatedResult(...)`.
  They contain no business logic.
- `ErrorOrHttpExtensions` is the only place that maps `ErrorOr` errors to
  HTTP status codes. Validation errors become validation problems, and
  `Success` becomes `204 No Content`.
- Request bodies are records in `DataTransferObjects/<Feature>`. Each one has a
  `<Request>Validator` (FluentValidation, in `Validators/<Feature>`) attached
  with `.AddEndpointFilter<ValidationFilter<TRequest>>()`. Optional fields are
  validated unconditionally. A change (PUT) request carries every editable field, and null on an optional field clears it; replacing only a sub-resource such as a picture uses its own PATCH route.
- `CurrentUser` binds the authenticated principal. Use `currentUser.RequiredId`
  on authenticated routes and `Id` only when anonymous access is allowed.
- Mappers in `Mappers` are static classes with `ToResponse` overloads. They
  convert user ids to invariant decimal strings and map paginated results with
  `PageResponse<T>.FromApplication`.
- Enums are serialized as strings (`JsonStringEnumConverter`). Playback also has
  a SignalR hub, request readers and consumers in `Hosts/Musify.Api/PlayBack`.

### Asynchronous processing

- The API never processes media. A handler publishes an event record from
  `Application/Events` through `IEventBus`, and the Worker consumes it.
- Events are positional records that carry everything the consumer needs
  (ids, bucket, source and destination keys, image sizes). Event and response
  names describe what happened or was requested, such as
  `CreateTrackResourcesEvent` and `TrackAudioProcessed`.
- Multi-step media work uses MassTransit routing slips. Each step is an
  `IActivity<TArguments, TLog>` in `Infrastructure/MassTransit/Activities/<Area>`
  with its own `Arguments` and `Logs` records and a `public const string
  ExecuteEndpointName` in kebab-case. `Compensate` undoes `Execute`, logs
  failures and returns `Failed(exception)`.
- Long-running state uses sagas in `MassTransit/Sagas`. Delivery uses the
  transactional outbox, so consumers must be idempotent.
- Periodic work is a `BackgroundService` job in `Infrastructure/Jobs`: a
  `PeriodicTimer` loop, a new scope per run through `IServiceScopeFactory`, an
  `internal RunAsync` method that tests call directly, and the interval read
  from validated configuration.

### Logging and errors

- Log messages and error descriptions are English and name the entity and id.
- Do not catch broad exceptions without the cancellation filter, and do not use
  exceptions for expected domain outcomes.
- Hosts call `UseExceptionHandler()` and `AddProblemDetails()` for unexpected
  failures. OpenTelemetry comes from `AddObservability`.

### Tests

- Each production project has a matching test project under `Tests/`. Tests
  target the layer's public behavior: handlers through their `Handle` method,
  validators, mappers, jobs through `RunAsync`, and API behavior through the
  Host. Follow the existing naming and layout of each test project.
- Tests follow the same C# rules as production code, including one type per
  file.

## Version control

- Do not add an AI `Co-Authored-By` trailer, or any other AI attribution line, to commit messages or pull request descriptions. Commits carry only the human author.
- Write commit messages in English. Make one logical change per commit.
- Do not bypass hooks or verification (for example `--no-verify`).
- Change only files that belong to the task. Leave unrelated modified files untouched and unstaged.
