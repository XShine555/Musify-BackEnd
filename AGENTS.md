# Backend repository rules

These rules apply to the entire Backend repository.

## Scope and boundaries

- Own the REST API, background worker, streaming gateway, persistence, domain and application logic, migrations, and backend tests.
- Keep the web client and deployment environment configuration outside this repository.
- For changes affecting runtime configuration, containers, or deployment
  contracts, follow the shared policy in [Deploy/AGENTS.md](../Deploy/AGENTS.md).
- Treat the generated OpenAPI document as the contract consumed by clients. Prefer backward-compatible API changes; coordinate breaking changes with client releases.
- When a change affects the OpenAPI contract, regenerate the affected client types and list any breaking change in the commit message.
- Keep credentials and deployment-only values out of source control. Read runtime configuration through the existing .NET configuration system.
- Keep signing keys, such as the RS256 stream-ticket keys, out of the repository.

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

## Code rules

Apply to new and touched code only. Generated code (EF migrations, API clients) is never edited by hand. Do not start repository-wide rewrites unless the task asks.

### General

- Write all technical text in English: code, comments, docs, logs, errors, commit messages. Use `-`, never the em dash.
- One responsibility per method and file. No empty scaffolding, no layers that only forward calls.
- Descriptive names. Booleans read as conditions (`isLoading`). Add units (`timeoutMilliseconds`, `sizeBytes`). Name meaningful limits (`MaxRetries`), not trivial literals.
- Return early on invalid input. Do not mutate arguments unless that is the method's job.
- Handle errors at the right layer and keep the detail. Never catch only to ignore, and never return empty data for a failure.
- Comment only a decision, constraint, or workaround the code cannot show. Never narrate the next line.
- Never commit secrets, keys, tokens, `.env` files, or real connection strings. Never log credentials.

### Paths

Every folder and file name is PascalCase with a lowercase extension: `Docs/Architecture.md`, `Scripts/Verify.sh`, `Musify.Api.Tests/PlaylistServiceTests.cs`. No hyphens, underscores, or spaces. A dot separates parts (`Api.Tests`).

Exceptions: names a tool requires (`README.md`, `AGENTS.md`, `LICENSE`, `Dockerfile`, `compose.yml`, `appsettings.json`, `launchSettings.json`, `global.json`, `nuget.config`, `Directory.*.props`, leading-dot names, `bin`, `obj`) and generated files. Rename with `git mv`; on Windows a case-only rename takes two steps.

### Naming

| Element | Style | Example |
| --- | --- | --- |
| Types, namespaces, methods, properties, events, enum members, constants | `PascalCase` | `TrackRepository` |
| Parameters, locals | `camelCase` | `trackId` |
| Private or internal fields | `_camelCase` | `_trackRepository` |
| Positional record parameters | `PascalCase` | `record Track(Guid Id, string Title)` |
| Enums | singular; flags plural | `OperationType`, `Permissions` |

Name event handlers `OnXClicked`. Pass boolean arguments by name: `GetUrlAsync(key, preventOverwrite: true, cancellationToken)`.

### Files

- Brace-delimited namespaces (`namespace X { }`), never file-scoped. The namespace equals the folder path.
- One top-level type per file, named after the file. Enums, records, DTOs, and interfaces get their own files. A private helper or test double may stay with its only consumer.
- Order `using` as `System`, packages, project. Remove unused ones.

### Data modeling

- Required data is non-nullable. Nullable reference types are on, warnings are errors, and `!` is never used to silence them.
- `null` means real absence (no current entry, lookup found nothing). Never use empty GUIDs, empty strings, or fake objects instead.
- One payload per operation, not one type with many optional fields. Use a small envelope plus specific payloads (`Start`, `Seek`, `SetPlaying`).
- A closed set (`Type`, `Mode`, state, source) is an enum, never a string. One enum per concept, one file each, `Unknown = 0` first. Validate enum values from clients, and keep wire values when replacing a string contract.
- Use a `record`, not a tuple.

```csharp
ErrorOr<Success> result = command.Type switch
{
    OperationType.Start => Start(state, command),
    OperationType.TakeOver => TakeOver(state, command.DeviceId),
    _ => Error.Validation(description: "Unknown operation type.")
};
```

### Conditions

Pattern matching is not allowed in conditions: no `is`, `is not`, `is null`, `is A or B`, `is { } x`, or type, property, and relational patterns. Compare with `==` and `!=`, join with `&&` and `||`, and group with parentheses. For a type check use a cast, or `as` plus a `null` comparison.

```csharp
// Wrong
if (_collection?.Playlist is not { } playlist)
    return;

if (command.Type is OperationType.Start or OperationType.TakeOver)
    Run(command);

// Right
var playlist = _collection?.Playlist;
if (playlist == null)
    return;

if (command.Type == OperationType.Start || command.Type == OperationType.TakeOver)
    Run(command);
```

### Statements and blocks

- The body never shares a line with its header. One statement goes on the next line without braces; several use a block.
- One blank line between members of a type (interfaces too).
- One blank line between steps of a method: read input, validate, load, check, change, save, return. Keep one step's statements together. Blank line after a closing `}` when code follows, and after a guard clause.
- One statement per line. Wrap lines over about 120 characters, one argument per line.
- No target-typed `new()` (`var tracks = new List<Track>();`). Omit `private`.
- Reread each touched method as a whole. A formatter does not decide the blocks.

```csharp
// Wrong
if (item == null) return Error.NotFound();
item.Title = command.Title; await database.SaveChangesAsync(cancellationToken);
return Result.Success;

// Right
if (item == null)
    return Error.NotFound();

item.Title = command.Title;

await database.SaveChangesAsync(cancellationToken);

return Result.Success;
```

### Parameters

- No optional parameters. No nullable parameter when a plain value means "none" (`double previewSeconds`, pass `0`).
- `CancellationToken` is always required, never `= default`, and passed through every async call.

### Async

- No `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()`. No unowned fire-and-forget.
- No `async void`, except where the signature forces it (event handler, `ICommand.Execute`). Then catch and report every exception inside.
- No `ConfigureAwait(false)` by default. Read time through `TimeProvider`, not `DateTime.Now` or `UtcNow`.

### Dependencies and logging

- Constructor injection. No service locators or mutable static singletons.
- Log with `ILogger<T>` and named placeholders (`"Playlist {PlaylistId} not found"`), never interpolation. Levels: `Debug` for development detail, `Information` for significant events, `Warning` for recoverable problems, `Error` (with the exception) for failures the user sees or data loss. Never log secrets. No `Console.WriteLine` or `Debug.WriteLine`.

### Tests

- Same rules as production code. xUnit: `[Fact]` for one behavior, `[Theory]` with `[InlineData]` for a table. Name methods as a sentence: `Rename_ReturnsForbidden_WhenUserIsNotOwner`.
- Deterministic: no `Thread.Sleep`, no real network outside explicit integration tests.

## Backend code rules

These describe how the existing code is written. Follow them in new code, and match the neighboring feature when a case is not covered. Where the code and the shared rules above disagree, the shared rules win for new and touched code.

### Application use cases (CQRS)

- A use case is one file named after the operation (`ChangePlayList.cs`,
  `GetTrackById.cs`). It holds the command or query record and its single
  handler, named `<Operation>Command`/`<Operation>Query` and
  `<Operation>CommandHandler`/`<Operation>QueryHandler`. A command or query with
  its single handler is the accepted exception to one type per file.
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
- Real handlers add logging and the cancellation-filtered `try`/`catch` around
  `SaveChangesAsync` to the load, check, apply, and save flow shown in the shared
  C# examples.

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
- Use PascalCase consistently for routes and every route segment. Preserve API
  compatibility when changing existing routes; provide a migration or
  compatibility path for any unavoidable breaking change.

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

## Database and asynchronous processing

- Include schema changes as EF Core migrations and review their production rollout order.
- Use one migration per logical schema change. Never edit a migration that has already been applied or merged; add a new one. Check that `Down` reverts the change.
- Prefer additive, backward-compatible database changes when old and new application versions may overlap during deployment.
- Keep message contracts and retry/idempotency behavior compatible with the existing MassTransit workflows.
- Do not make the API or worker depend on a frontend build or checkout.

## Tests

- Each production project has a matching test project under `Tests/`. Tests
  target the layer's public behavior: handlers through their `Handle` method,
  validators, mappers, jobs through `RunAsync`, and API behavior through the
  Host. Follow the existing naming and layout of each test project.

## Verification and documentation

- Run `bash Scripts/Verify.sh` before finishing a change.
- The script runs, in order, and reports every failed step at the end: `dotnet format whitespace` and `dotnet format style --severity warn` with `--verify-no-changes` on `Musify.slnx`; `dotnet build Musify.slnx`; and `dotnet test --solution Musify.slnx`. `Musify.Api.Tests` and `Musify.Infrastructure.Tests` use Testcontainers, so they run only when `docker info` succeeds; otherwise the other test projects run and the skipped ones are listed.
- For backend code changes, restore and build `Musify.slnx`, then run its relevant test projects.
- Update OpenAPI and operational documentation when routes, configuration, migrations, ports, or health behavior change.
- Document required runtime configuration without including real credentials.

## Version control

- Do not add an AI `Co-Authored-By` trailer, or any other AI attribution line, to commit messages or pull request descriptions. Commits carry only the human author.
- Write commit messages in English. Make one logical change per commit.
- Do not bypass hooks or verification (for example `--no-verify`).
- Change only files that belong to the task. Leave unrelated modified files untouched and unstaged.
