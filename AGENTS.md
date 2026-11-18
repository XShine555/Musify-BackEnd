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
- Keep shared NuGet versions in `Directory.Packages.props` and shared build settings in `Directory.Build.props`. The standard analyzers and build properties come from `Directory.Packages.Standards.props` and `Directory.Build.Standards.props`, which are generated from `Standards`; do not edit them here.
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

<!-- BEGIN shared:general (generated from Standards/Agents/General.md; edit it there) -->
## General rules

Base rules for every repository and every language. Language, framework, and infrastructure rules add to them. If two rules conflict, the more specific one wins, then the project's own `AGENTS.md`.

Apply the rules to new and touched code. Do not rewrite untouched files unless the task asks for it. Never edit generated files by hand.

### Language and text

- Write all technical text in English: code, comments, docs, logs, errors, scripts, commit messages.
- User-facing copy follows the product's localization. The language of the chat does not change the language of the repository.
- Keep official framework, tool, and API names unchanged.
- Use `-`, never the em dash.

### Code quality

- One responsibility per function, file, and component. Split validation, data access, transformation, state changes, and presentation.
- Create files, folders, and abstractions only for a real responsibility or real reuse. No empty scaffolding, no layer that only forwards calls.
- Use descriptive names. Booleans read as conditions. Add units when unclear.

  | Avoid | Use |
  | --- | --- |
  | `tmp`, `obj`, `res`, `cfg` | `pendingUpload`, `userProfile`, `response`, `retryOptions` |
  | `loading`, `notEnabled` | `isLoading`, `isDisabled` |
  | `timeout`, `size` | `timeoutMilliseconds`, `sizeBytes` |

- Name meaningful limits and durations (`maxRetries = 3`). Do not extract trivial literals.
- Return early on invalid input:

  ```ts
  // Wrong
  if (user) {
      if (user.isActive) {
          save(user);
      }
  }

  // Right
  if (!user || !user.isActive) {
      return;
  }

  save(user);
  ```

- Do not mutate arguments or shared data unless that is the function's job.
- Handle errors at the right layer and keep the diagnostic detail. Never swallow them:

  ```ts
  // Wrong
  try { return load(id); } catch { return []; }

  // Right: recover only when you can, otherwise let it reach the layer that can.
  ```

- Keep one style per repository. A different pattern needs a documented reason.
- Never commit secrets, keys, tokens, `.env` files, or real connection strings. Use placeholders. Never log credentials.

### Data modeling

- Required data is non-nullable. Use `null` only for real absence (no current item, lookup found nothing).
- Do not replace `null` with `""`, an empty id, a fake object, or a null-forgiving assertion (`!`).
- One payload per operation. Do not build one type with many optional fields:

  ```ts
  // Wrong
  type Command = { kind: string; trackId?: string; position?: number; volume?: number };

  // Right
  type Command =
      | { kind: 'Play'; trackId: string }
      | { kind: 'Seek'; position: number }
      | { kind: 'SetVolume'; volume: number };
  ```

- A closed set (state, mode, kind, source) is an enum or a union of literals, never a free string. Convert wire values at one boundary and validate external input.
- A partial update marks "unchanged" and "cleared" explicitly. Do not make every field nullable.
- Use a named type or record instead of a tuple. Do not use optional parameters to hide cases.

### Comments

- Comment only a decision, constraint, or workaround that the code and its names cannot show.
- Never narrate the next line. A comment does not replace a good name or a blank line.

### Logging

| Level | Use | Example |
| --- | --- | --- |
| Debug | Development detail | request flow, state change |
| Information | Expected, significant event | sign-in, upload completed |
| Warning | Recoverable problem | retry, fallback, stale response |
| Error | Failure the user sees or data loss, with the exception | save failed |

- Use templates with named placeholders, not string interpolation: `"Playlist {PlaylistId} not found"`.
- Never log tokens, passwords, or other secrets.

### Blocks and formatting

A formatter fixes whitespace. It does not decide which statements belong together. You do, in every change.

- One statement per line.
- One blank line between steps: read input, validate, load, check, change, save, return.
- Keep the statements of one step together. No blank line between every statement.
- Blank line after a closing `}` when more code follows. `else`, `catch`, `finally` stay attached.
- Blank line after a guard clause and before the final `return` (unless the function has one step).
- No double blank lines, none after `{` or before `}`.
- Long argument lists, conditions, and chains go one item per line.
- Before finishing, reread each touched function as a whole.

```ts
// Wrong
const user = await loadUser(id);
if (!user) return;
user.name = name; await save(user);
return user;

// Right
const user = await loadUser(id);

if (!user) {
    return;
}

user.name = name;
await save(user);

return user;
```

### Paths

Every folder and file name is PascalCase, with a lowercase extension. The only exception is everything inside `Src/`, `static/`, and `public/` of a web project, which follows the framework's convention.

```text
Docs/ConnectedDevelopment.md
Compose/Overlays/Production.yml
Scripts/Verify.sh
Api.Tests/PlaylistServiceTests.cs
Src/routes/user-settings/+page.svelte        (web project, inside Src/)
Src/lib/components/PlayerBar.svelte
Src/lib/stores/audio-player.svelte.ts
```

| Wrong | Right |
| --- | --- |
| `docs/connected-development.md` | `Docs/ConnectedDevelopment.md` |
| `compose_overlays/prod.yml` | `Compose/Overlays/Production.yml` |
| `my script.sh` | `MyScript.sh` |
| `Verify.SH` | `Verify.sh` |

Rules:

- No hyphens, underscores, or spaces. A dot separates PascalCase parts: `Api.Tests`, `Api.ConnectedDevelopment.Dockerfile`.
- A numeric prefix is allowed where order matters: `00-Common.conf`, `01-Default.conf` (two digits, hyphen, PascalCase).
- Tool-mandated names stay as the tool requires:
  - Leading-dot names and everything inside a leading-dot folder (`.gitea`, `.vscode`, `.env`, `.gitignore`).
  - `README.md`, `AGENTS.md`, `LICENSE`, `Dockerfile`, `compose.yml`, `package.json`, `tsconfig.json`, `appsettings.json`, `launchSettings.json`, `global.json`, `nuget.config`, `Directory.*.props`, lock files, and `<tool>.config.<ext>` (`vite.config.ts`).
  - Folders `node_modules`, `static`, `public`, `bin`, `obj`.
  - Compound extensions that tools pair by name: `Page.axaml.cs`, `Name.test.ts`, `Name.d.ts`.
- Generated files (EF Core migrations, generated API clients) keep the generator's names.
- Other justified exceptions go in `naming.allow` of the repository in `Standards/Repos.json`, with a reason.

Web projects (`naming.webSource` set in `Repos.json`), inside `Src/`, `static/`, and `public/`:

| What | Convention | Example |
| --- | --- | --- |
| Route folders | lowercase kebab-case (URL segments) | `Src/routes/user-settings` |
| Route special files | framework names | `+page.svelte`, `+layout.ts`, `+server.ts` |
| Components | PascalCase | `PlayerBar.svelte` |
| Modules, styles, assets, other folders | kebab-case | `audio-player.svelte.ts`, `theme-tokens.css`, `logo-dark.svg` |

The source root itself is named `Src/` (SvelteKit: `kit.files.src = 'Src'`); everything below it follows the table. Outside `Src/` a web project follows the general rule: `Docs/`, `Scripts/`, `Tests/`.

To add another framework, add its convention to this table and a new `webSource` value in `Scripts/CheckNames.mjs`.

Rename with `git mv`. On a case-insensitive file system a case-only rename takes two steps (`git mv a a.tmp && git mv a.tmp A`).

Check: `node <Standards>/Scripts/CheckNames.mjs --repo <Name>` (in CI add `--root <workspace>`). It lists each violation with the suggested name and exits with 1.

### Types and files

- One top-level type per file, named after the file. Records, DTOs, interfaces, and enums with their own meaning get their own file. No catch-all `Models` or `Contracts` files.
- Small types used by one consumer (props, local shapes) stay beside it.

### Asynchronous work

- Never block on async work (`.Result`, `.Wait()`, a sync wrapper).
- Every task or promise has an owner: awaited, returned, or observed with its failures handled. No fire-and-forget.
- Run independent work in parallel. Keep dependent work sequential.

### Tooling

- If a tool can check a rule (`.editorconfig`, analyzer, ESLint, Prettier), the tool enforces it. The text gives the reason and an example.
- Shared config files start with "Generated from Standards. Edit it there." Change `Standards`, then run its sync script. Do not edit them in a project.
- Line endings are LF everywhere (`.gitattributes`: `* text=auto eol=lf`, `.editorconfig`: `end_of_line = lf`).
<!-- END shared:general -->

<!-- BEGIN shared:csharp (generated from Standards/Agents/CSharp.md; edit it there) -->
## C# rules

For handwritten C# code and tests. Generated code keeps its generator's style. Apply to new and touched code only.

### Naming

Follow [Microsoft's naming conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/identifier-names), plus:

| Element | Style | Example |
| --- | --- | --- |
| Types, namespaces, methods, properties, events, enum members, constants | `PascalCase` | `TrackRepository`, `MaxRetries` |
| Parameters, locals, primary-constructor parameters | `camelCase` | `trackId` |
| Private or internal fields (not constants) | `_camelCase` | `_trackRepository` |
| Positional record parameters | `PascalCase` | `record Track(Guid Id, string Title)` |
| Flag enums plural, other enums singular | | `Permissions`, `OperationType` |

- No `_` prefix on properties, parameters, or locals. No double underscores.
- Pass boolean arguments by name:

  ```csharp
  await storage.GetUploadUrlAsync(bucket, key, preventOverwrite: true, cancellationToken);
  ```

### Namespaces and files

- Brace-delimited namespaces (`namespace X { }`), never file-scoped.
- Namespace = folder path under the project's root namespace. One top-level type per file, named after the file.
- Enums, records, DTOs, and interfaces each get their own file.
- Several types in one file only for a private helper or test double used by one consumer. Explain any other case.
- Order `using` as `System`, packages, project. Remove unused ones.

### Conditions

Pattern matching is not allowed in conditions. Compare explicitly with `==` and `!=`, and join with `&&` and `||`.

Forbidden: `is`, `is not`, `is null`, `is not null`, `is A or B`, `is not (A or B)`, `is { } x`, `is Type x`, relational and property patterns.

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

For a type check, use a cast or `as` plus a `null` comparison. Group mixed conditions with parentheses:

```csharp
if (command.Type != OperationType.Start
    && command.Type != OperationType.TakeOver
    && state.ActiveDeviceId != command.DeviceId)
    return Error.Conflict(description: "Another device owns the operation.");
```

### Closed sets as enums

- A `Type` or `Mode` property is not a string when the application controls its values. Use an enum, one per concept, one per file, with `Unknown = 0` first.
- Validate enum values from clients (undefined numbers, bad defaults).
- Changing a string contract to an enum keeps the wire values (explicit mapping), updates OpenAPI, and regenerates clients.

```csharp
ErrorOr<Success> result = command.Type switch
{
    OperationType.Start => Start(state, command),
    OperationType.TakeOver => TakeOver(state, command.DeviceId),
    _ => Error.Validation(description: "Unknown operation type.")
};
```

### Nullability

- Nullable reference types are on and warnings are errors. Never silence them with `!`.
- Required data is non-nullable. `null` means real absence (empty queue has no current entry; a lookup found nothing). Never use empty GUIDs, empty strings, or fake objects instead.
- A request with a discriminator and many optional fields allows invalid combinations. Split it: a small envelope (id, version, device) plus one payload per operation (`Start`, `Seek`, `SetPlaying`), each with only its required data.
- A compatibility adapter may read an old optional format and map it to the specific model. It must not bring back the generic nullable record.
- No tuples (`(string Name, int Count)`) in parameters, returns, fields, or locals. Use a `record`.

### Statements and members

- The body never shares a line with its header (`if`, `else`, `for`, `foreach`, `while`, `using`, `lock`, methods, lambdas with blocks). One statement goes on the next line without braces. Several statements use a block.

  ```csharp
  // Wrong
  if (track == null) return;
  foreach (var item in items) collection.Add(item);

  // Right
  if (track == null)
      return;

  foreach (var item in items)
      collection.Add(item);
  ```

- One blank line between members of a type, interfaces included:

  ```csharp
  public interface IMediaPlayback
  {
      event Action? Ended;

      void Pause();

      void Resume();
  }
  ```

- No target-typed `new()`. Write `var tracks = new List<Track>();`.
- Omit `private`. Write a modifier only when it changes visibility.

### Parameters

- No optional parameters. Every caller passes every argument.
- No nullable parameter when a plain value means "none". Use `double previewSeconds` and pass `0`.
- `CancellationToken` is always required, never `= default`.

```csharp
// Wrong
Task PlayAsync(Uri uri, double? previewSeconds = null, CancellationToken cancellationToken = default);

// Right
Task PlayAsync(Uri uri, double previewSeconds, CancellationToken cancellationToken);
```

### Async

- Pass the `CancellationToken` through every async call.
- No `async void`, except where the signature forces it (event handler, `ICommand.Execute`). Then catch and report every exception inside.
- No `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()`. No unowned fire-and-forget.
- No `ConfigureAwait(false)` by default. Use it only in context-free library code.
- Read time through an injected `TimeProvider`, not `DateTime.Now` or `UtcNow`.

### Dependencies and logging

- Constructor injection (primary constructors are fine). No service locators or mutable static singletons.
- Log with `ILogger<T>` and templates, at the levels in the general rules. Replace `Debug.WriteLine` and `Console.WriteLine` in code you touch.

### Blocks

The general block rules apply. In C#, wrap lines over about 120 characters, one argument or clause per line.

```csharp
// Wrong
public async ValueTask<ErrorOr<Success>> Handle(RenameCommand command, CancellationToken cancellationToken)
{
    var item = await database.Items.FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
    if (item == null)
        return Error.NotFound();
    if (item.OwnerId != command.UserId)
        return Error.Forbidden();
    item.Title = command.Title; await database.SaveChangesAsync(cancellationToken);
    return Result.Success;
}

// Right
public async ValueTask<ErrorOr<Success>> Handle(RenameCommand command, CancellationToken cancellationToken)
{
    var item = await database.Items.FirstOrDefaultAsync(
        x => x.Id == command.Id,
        cancellationToken);

    if (item == null)
        return Error.NotFound();

    if (item.OwnerId != command.UserId)
        return Error.Forbidden();

    item.Title = command.Title;

    await database.SaveChangesAsync(cancellationToken);

    return Result.Success;
}
```

The example leaves out logging and error handling that real code needs.

### Tests

- Same rules as production code.
- xUnit: `[Fact]` for one behavior, `[Theory]` with `[InlineData]` for a table. Name methods as a short sentence: `RenameItem_ReturnsForbidden_WhenUserIsNotOwner`.
- Deterministic: no `Thread.Sleep`, no real network (except explicit integration tests), no assertion that wall-clock time can break.

### Review before finishing

- String discriminators that should be enums. Any pattern matching (`is`, `is not`, `is A or B`) in conditions.
- Body on the header line. Missing blank lines between members and steps.
- Optional parameters, `CancellationToken = default`. Boolean arguments without names.
- Nullable fields whose absence means "another operation does not use this". Hidden sentinels.
- Enum validation and wire compatibility.
- Casing and `_` prefix.
- Do not copy existing violations.
<!-- END shared:csharp -->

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
- The script runs, in order, and reports every failed step at the end: `sync.mjs --check` for this repository; `dotnet format whitespace` and `dotnet format style --severity warn` with `--verify-no-changes` on `Musify.slnx`; `dotnet build Musify.slnx`; and `dotnet test --solution Musify.slnx`. `Musify.Api.Tests` and `Musify.Infrastructure.Tests` use Testcontainers, so they run only when `docker info` succeeds; otherwise the other test projects run and the skipped ones are listed.
- After a change in `Standards`, run `node ../Standards/Scripts/Sync.mjs` (without `--check`) to update the generated files.
- For backend code changes, restore and build `Musify.slnx`, then run its relevant test projects.
- Update OpenAPI and operational documentation when routes, configuration, migrations, ports, or health behavior change.
- Document required runtime configuration without including real credentials.

<!-- BEGIN shared:version-control (generated from Standards/Agents/VersionControl.md; edit it there) -->
## Version control

- Do not add an AI `Co-Authored-By` trailer, or any other AI attribution line, to commit messages or pull request descriptions. Commits carry only the human author.
- Write commit messages in English. Make one logical change per commit.
- Do not bypass hooks or verification (for example `--no-verify`).
- Change only files that belong to the task. Leave unrelated modified files untouched and unstaged.
<!-- END shared:version-control -->
