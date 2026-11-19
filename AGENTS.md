# Backend

REST API, background worker, and streaming gateway for Musify (.NET 10).

## Scope

- This repo owns: the API, worker, streaming gateway, persistence, domain and application logic, migrations, and backend tests.
- The web client and deployment configuration live outside. For runtime configuration, containers, or deployment contracts, follow [Deploy/AGENTS.md](../Deploy/AGENTS.md).
- The generated OpenAPI document is the client contract. Prefer backward-compatible changes. Coordinate breaking changes with client releases and list them in the commit message.
- When the OpenAPI contract changes, regenerate the affected client types.
- Read runtime configuration through the .NET configuration system. Keep credentials, deployment values, and signing keys (such as the RS256 stream-ticket keys) out of the repo.

## Architecture

- Layers: Domain, Application, Infrastructure, Hosts, Tests. Dependencies point inward:
  - Domain has no project references.
  - Application depends on domain contracts.
  - Infrastructure implements external concerns.
  - Hosts compose the layers and stay thin.
- Use Clean Architecture and CQRS. Each use case is a command or query handled through the mediator.
- No web types (ASP.NET Core, HTTP context, routes, HTTP models) in Domain, Application, or Infrastructure. A justified exception is documented in the architecture docs.
- Organize Application code by business feature, like `Tracks` and `PlayLists`:
  - Use-case files and handlers at the feature root, response contracts in `Responses/`.
  - Supporting models in `Models/`, reusable behavior in `Services/`. `PlayBack` follows this.
  - Create folders only for a real responsibility. No empty scaffolding or one folder per class.
  - Feature helpers stay in the feature. Application-wide `Contracts` and `Services` are only for shared code.
- Namespaces match folders. When reorganizing, update imports, DI registration, and architecture docs, and keep API and persistence contracts.
- NuGet versions live in `Directory.Packages.props`, build settings in `Directory.Build.props`.
- A new project goes in `BackEnd.slnx` and the matching architecture folder.
- Docker build contexts stay at the repo root so central build files restore.

Solution layout:

- `Core/Musify.Domain`: `Entities/<Area>`, `ValueObjects` (value objects and enums).
- `Core/Musify.Application`: features (Albums, Likes, Mixes, PlayBack, PlayLists, Tracks, Users, ...), `Contracts` (ports), `Configuration`, `Events`, `Services`, `Shared`.
- `Core/Musify.Infrastructure`: `Persistence` (EF Core, migrations), `MassTransit` (consumers, sagas, activities), `Services` (storage, pictures, transcoding, stream tickets), `Jobs`, `Configuration`, `Observability`.
- `Hosts/Musify.Api`, `Hosts/Musify.Worker`, `Hosts/Musify.StreamingGateway`.
- `Tests/Musify.<Project>.Tests`: one test project per production project.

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

Follow the standard .NET and Microsoft conventions, which are the ones the wider ecosystem uses. No spaces in any name. Extensions are lowercase.

- .NET code and projects use PascalCase, and a dot separates parts: `Musify.Api.Tests`, `Core/Musify.Domain`, `Tracks/GetTrackQuery.cs`. A C# file is named after its top-level type, and a folder matches its namespace segment.
- Non-code files and folders (documentation, scripts, configuration, assets) use lowercase `kebab-case`: `docs/message-queue-review.md`, `scripts/wsl-docker-bridge.py`. This is the standard in the wider ecosystem and in Microsoft documentation.
- Names a tool or convention requires keep their form: `README.md`, `AGENTS.md`, `LICENSE`, `Dockerfile` (and `Musify.Api.Dockerfile`), `compose.yml`, `appsettings.json`, `launchSettings.json`, `global.json`, `nuget.config`, `Directory.*.props`, `Directory.Packages.props`, `BackEnd.slnx`, leading-dot names, `bin`, `obj`, and generated files such as EF migrations.
- Rename with `git mv`; on Windows a case-only rename takes two steps.
- Existing files that do not follow this are renamed only when the task touches them, not in a repository-wide rename.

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
    _ => Error.Validation(description: "UnKnown operation type.")
};
```

### Conditions

Pattern matching is not allowed to compare values or `null`. Compare with `==` and `!=`, join with `&&` and `||`, and group with parentheses.

Forbidden: `is null`, `is not null`, `is A or B`, `is not (A or B)`, `is { } x`, and constant, property, and relational patterns.

Allowed, and required for type checks: a type pattern that declares the converted variable, for a generic `T` or a known type: `is T value`, `is not T value`, `is Track track`, `is not Track track`. Use `is T` or `is not T` without a variable when you only need the check. Never use `as` plus a null check for a type check.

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

// Wrong: type check with as and null
var person = value as Person;
if (person == null)
    return;

// Right: type check with a declared variable
if (value is not Person person)
    return;

if (item is Track track)
    Play(track);
```

Group mixed conditions with parentheses:

```csharp
if (command.Type != OperationType.Start
    && command.Type != OperationType.TakeOver
    && state.ActiveDeviceId != command.DeviceId)
    return Error.Conflict(description: "Another device owns the operation.");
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

## Use cases (CQRS)

- One file per use case, named after the operation (`ChangePlayList.cs`). It holds the command or query record and its single handler (the accepted exception to one type per file).
- Names: `<Operation>Command` / `<Operation>Query`, `<Operation>CommandHandler` / `<Operation>QueryHandler`.
- Commands implement `ICommand<ErrorOr<T>>`, queries `IQuery<ErrorOr<T>>`, handlers `ICommandHandler` / `IQueryHandler`. `Handle` returns `ValueTask<ErrorOr<T>>`.
- Handlers use primary-constructor injection. They depend on Application contracts (`IDatabase`, `IEventBus`, `IStorageService`) and validated configuration classes, never on Infrastructure types.
- Return expected failures as errors, never throw: `Error.NotFound()`, `Unauthorized()`, `Forbidden()`, `Conflict()`, `Validation()`, `Failure(description: ...)`.
- Handler order: load, check existence, check ownership, apply changes, save.
- Wrap `SaveChangesAsync` and event publishing in `try` / `catch (Exception exception) when (!cancellationToken.IsCancellationRequested)`. Log the exception and return `Error.Failure(...)`.
- Logs: `LogInformation` for expected outcomes, `LogWarning` for authorization failures, `LogError` for exceptions. Name the entity and id.
- Read-only queries use `AsNoTracking()` and project to `<Name>ApplicationResponse` records (in `Responses`) with `FromEntity`. Collections use `PaginatedResponse<T>`.
- Behavior shared by a feature's handlers goes in the feature's `Services`. Cross-feature behavior (`UploadIntentValidator`) goes in the application-wide `Services`.

## Domain and persistence

- Entities are plain classes with `[Table]`, `[Key]`, `[Required]`, `[MaxLength]`. Required members use `required`, ids default to `Guid.NewGuid()`, timestamps are UTC.
- Auditable entities implement `IAuditable` (filled by `AuditableEntityInterceptor`). Soft delete uses `LifeCycleStatus`.
- Closed sets are enums in `ValueObjects` (`LifeCycleStatus`, `PlaylistVisibility`, `ProcessingStatus`, `UploadIntentStatus`).
- Fluent mapping that annotations cannot express (owned types, composite keys, indexes, relationships) goes in `Database.OnModelCreating`. `Database` implements the `IDatabase` port and is registered scoped with `AddDatabase`.
- Bulk changes use `ExecuteUpdateAsync` / `ExecuteDeleteAsync`.

## Database and messaging

- Every schema change is an EF Core migration in `Core/Musify.Infrastructure/Persistence/Migrations`, one per logical change. Check that `Down` reverts it and review the production rollout order.
- Never edit an applied or merged migration. Add a new one.
- Prefer additive, backward-compatible changes, since old and new versions may overlap during a deploy.
- Keep message contracts and retry and idempotency behavior compatible with existing MassTransit workflows.
- The API and worker never depend on a frontend build or checkout.

## Configuration

- A configuration class has `public const string SectionName`, data-annotation validation (`[Required]`, `[Range]`), and safe defaults. Computed paths use `StorageKey.Combine`.
- Register with `AddValidatedOptions<T>` (Application) or `AddOptionsWithValidateOnStart<T>().Bind(GetRequiredSection(...)).ValidateDataAnnotations()` (Infrastructure, Gateway), then expose the value as a singleton. Consumers inject the class, not `IOptions<T>`.
- Each Infrastructure area has one `Add<Area>` extension on `IServiceCollection` in a `*DependencyInjection.cs` or `*Extensions.cs` file. Hosts only call these.

## HTTP layer (`Hosts/Musify.Api`)

- One static `<Feature>Endpoints` class per feature with `Map<Feature>Endpoints(this IEndpointRouteBuilder app)`, registered in `Program.cs`. It uses `app.MapGroup("/route").WithTags("Feature")`.
- Every route sets `.WithName`, `.WithSummary` (Title Case sentence ending in a period), and `.Produces...` for each status code, including `ProducesValidationProblem()`, `401`, `404`. Mutating routes call `.RequireAuthorization()`.
- Route handlers are `private static async Task<IResult>` methods in the same class. They take `IMediator`, `CurrentUser`, route and query values, and the `CancellationToken`; send one command or query; and return `result.ToHttpResult()`, `ToHttpResult(mapper)`, or `ToCreatedResult(...)`. No business logic.
- `ErrorOrHttpExtensions` is the only place that maps `ErrorOr` errors to status codes. `Success` becomes `204 No Content`.
- Request bodies are records in `DataTransferObjects/<Feature>`. Each has a `<Request>Validator` (FluentValidation, in `Validators/<Feature>`) attached with `.AddEndpointFilter<ValidationFilter<TRequest>>()`. Validate optional fields unconditionally.
- A change (`PUT`) carries every editable field, and `null` on an optional field clears it. Replacing only a sub-resource such as a picture uses its own `PATCH` route.
- Use `currentUser.RequiredId` on authenticated routes and `Id` only when anonymous access is allowed.
- Mappers in `Mappers` are static classes with `ToResponse` overloads. User ids become invariant decimal strings. Pages map with `PageResponse<T>.FromApplication`.
- Enums serialize as strings (`JsonStringEnumConverter`). The playback SignalR hub, request readers, and consumers are in `Hosts/Musify.Api/PlayBack`.
- Routes and every route segment are lowercase `kebab-case` (`/playback/queue/commands`, `/users/{id}/listening-history`). Route parameters are camelCase. Keep existing routes compatible; give an unavoidable breaking change a migration or compatibility path.
- Hosts call `UseExceptionHandler()` and `AddProblemDetails()`. OpenTelemetry comes from `AddObservability`.

## Asynchronous processing

- The API never processes media. A handler publishes an event record from `Application/Events` through `IEventBus`, and the Worker consumes it.
- Events are positional records with everything the consumer needs (ids, bucket, source and destination keys, image sizes). Names say what happened or was requested (`CreateTrackResourcesEvent`, `TrackAudioProcessed`).
- Multi-step media work uses MassTransit routing slips. Each step is an `IActivity<TArguments, TLog>` in `Infrastructure/MassTransit/Activities/<Area>` with its own `Arguments` and `Logs` records and `public const string ExecuteEndpointName` in kebab-case. `Compensate` undoes `Execute`, logs failures, and returns `Failed(exception)`.
- Long-running state uses sagas in `MassTransit/Sagas`. Delivery uses the transactional outbox, so consumers must be idempotent.
- Periodic work is a `BackgroundService` job in `Infrastructure/Jobs`: a `PeriodicTimer` loop, a new scope per run through `IServiceScopeFactory`, an `internal RunAsync` that tests call directly, and the interval from validated configuration.
- Do not catch broad exceptions without the cancellation filter, and do not use exceptions for expected domain outcomes.

## Backend tests

- Each production project has a matching test project under `Tests/`.
- Test the public behavior of each layer: handlers through `Handle`, validators, mappers, jobs through `RunAsync`, API behavior through the Host.
- Follow the naming and layout of each test project.

## Verification

- Before finishing, run `dotnet format whitespace --verify-no-changes`, `dotnet format style --severity warn --verify-no-changes`, `dotnet build BackEnd.slnx` and `dotnet test --solution BackEnd.slnx`. `Musify.Api.Tests` and `Musify.Infrastructure.Tests` use Testcontainers and need Docker running.
- Update OpenAPI and operational docs when routes, configuration, migrations, ports, or health behavior change.
- Document required runtime configuration without real credentials.

## Version control

- No AI `Co-Authored-By` trailer or other AI attribution in commits or pull requests.
- Commit messages in English, one logical change per commit.
- Never bypass hooks or verification (`--no-verify`).
- Touch only files that belong to the task. Leave unrelated modified files unstaged.
