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

<!-- BEGIN shared:general (generated from Standards/agents/general.md; edit it there) -->
## General rules

These rules apply to every Musify repository and to every language. Language-specific details live in the language rules. Apply them to new and touched code; do not start repository-wide rewrites of existing files unless the task asks for it. Generated files keep their generator's layout and naming, and are never edited by hand.

### Language and written text

- Write all written text in English: code, identifiers, comments, documentation (`AGENTS.md`, README files, plans, guides), error messages, log messages, diagnostics, scripts, configuration text, and commit messages. An explicitly requested exception may use another language.
- Keep official framework, tool, and API contract names unchanged.
- User-facing copy follows the product's localization requirements. It never determines the language of technical text.
- The language of the chat is not regulated by these rules. The language used in a conversation does not change the language of what is written to the repository: do not introduce Spanish or mixed-language documentation, comments, or messages.
- Use the ASCII hyphen (`-`) instead of an em dash (Unicode U+2014) in documentation, comments, developer-facing text, and user-facing copy.

### Code quality and maintainability

- Keep code clean, readable, maintainable, and consistently formatted. Prefer clear, maintainable solutions over quick workarounds, and avoid unnecessary duplication and unjustified complexity.
- Apply the Single Responsibility Principle. Separate validation, data access, transformations, state changes, transport, and presentation into readable logical blocks and focused methods, modules, or components. Avoid classes, methods, and files that take on unrelated responsibilities, and layers that only forward calls.
- Create files, directories, and abstractions only for a real responsibility or reuse. Avoid empty scaffolding, one folder per class, catch-all directories, and duplicated models or DTOs.
- Use descriptive names for variables, methods, classes, and properties. Avoid ambiguous names such as `x`, `tmp`, `aux`, `obj`, `res`, `cfg`, or `val` when a more precise meaning exists.
- Boolean names express a condition (`isLoading`, `hasSession`, `canUpload`). Avoid unnecessary negation and names that leave the meaning of `true` unclear.
- Include units in names when ambiguity is possible (`timeoutMilliseconds`, `durationSeconds`, `sizeBytes`).
- Name significant limits, durations, and domain values. Avoid scattered magic numbers and repeated configuration strings, but do not extract trivial literals into constants unless that adds meaning.
- Avoid nested conditional expressions, excessive chaining, and operators that hide side effects or branching. Introduce intermediate variables when they explain an operation's meaning.
- Prefer early returns for validation and error cases to reduce nesting.
- Do not mutate arguments or shared data unless mutation is an explicit part of the function's responsibility.
- Handle errors at the appropriate layer and keep useful diagnostic information. Do not replace failures with empty data, and do not catch exceptions only to ignore them. Expected or recoverable failures need explicit recovery.
- Keep one consistent style across the repository. Introduce a different pattern only when there is a clear technical reason, and document that reason.
- Review both file boundaries and function responsibilities before completing a change. Refactor violations in the touched feature instead of repeating them. Existing violations are not a precedent for new code.
- Never commit secrets, signing keys, `.env` files, tokens, or real connection strings. Use placeholders in samples and documentation, and never log credentials.

### Data modeling

- Make required data non-nullable by default. Do not make a field nullable or optional merely because a different operation does not use it.
- Use `null` only for meaningful absence in the domain or lifecycle, such as a missing related entity, an unsuccessful lookup, or no current queue entry. Document the meaning when it is not obvious.
- Do not replace `null` with empty strings, empty ids, fake objects, arbitrary defaults, or null-forgiving assertions. An empty collection is valid only when it represents a real empty result; it is not a substitute for required input. Use a default value only when the default is defined behavior, such as starting without shuffle.
- Model distinct operations with specific typed payloads or discriminated unions; keep only genuinely shared metadata in a common envelope. Avoid one request type with many mutually exclusive optional fields, because it hides invariants and permits invalid combinations.
- For partial changes, distinguish unchanged from explicitly cleared with a specific change or operation model, not by making every property nullable.
- Reject missing or null required input at the boundary, and update generated client contracts when a model changes.
- Model finite, application-defined sets (operation types, visibility, states, modes, sources, placements, upload stages, and other discriminators) as enums in C# or unions of string literals in TypeScript, never as free strings or collections of allowed strings. Use one enum or union per concept, and do not reuse a generic one for unrelated concepts. Reserve strings for real text, identifiers, and externally open-ended values.
- Convert external text and wire values into those closed types at one clearly defined boundary, validate input from clients and external data (including undefined numeric values and invalid defaults), and preserve existing wire and persistence contracts when introducing them.
- Give grouped values a name and a type that can evolve (a `record` in C#, a named type in TypeScript) instead of positional tuples.
- Do not use optional parameters to hide cases, and do not make a parameter nullable when a plain value already expresses "none". Cancellation is always passed explicitly.

### Comments

- Write comments only when they are strictly necessary: a decision, constraint, workaround, or non-obvious reason that the code and its names cannot express. Do not write documentation comments by default.
- Never write a comment that narrates what the next line does. Comments do not replace blank-line separation or good names.

### Logging

- Log what matters for diagnosing the application, at the right level: `Debug` for development detail (request flow, state transitions), `Information` for expected significant events (sign-in, upload completed, playback session started), `Warning` for recoverable problems (a retry, a fallback, an ignored stale response, an authorization failure), and `Error` for failures that the user sees or that lose data, always with the exception.
- Use structured message templates with named placeholders, never string interpolation. Name the entity and its id in the message.
- Never log tokens, passwords, authorization codes, or other secrets.

### Blocks and formatting

Code must never be a dense sequence of statements without spacing. Formatters normalize whitespace but do not decide which statements belong together: whoever writes the code must write that separation, in every change, including small edits.

- Write one statement per line. Never join statements with `;` on one line.
- Inside a function, separate conceptual steps with one blank line: read inputs, validate, load data, check existence and ownership, change state, perform the external operation, save or publish, and build or return the result.
- Keep the statements of one step together. Do not put a blank line between every statement, and do not put a whole function in one block. Do not add meaningless intermediate variables just to imitate an example.
- Leave a blank line after the closing `}` of a block (`if`, loops, `try`, and so on) when another statement follows in the same scope. `else`, `catch`, `finally`, and the `while` of a `do` loop stay attached to their block.
- Separate a guard clause (an early `return` or `throw`) from the code it protects, and leave a blank line before the final `return` when it follows a different step. A function with only one step needs none.
- Use exactly one blank line between blocks. No consecutive blank lines, and no blank line right after `{` or right before `}`.
- Write long argument lists, conditions, object initializers, collection literals, and call chains across several lines, one argument or clause per line, when a line passes the line width of the language or when that makes the parts easier to read.
- Before finishing, reread every touched function as a whole and check its blocks. Passing the formatter or the linter does not mean the code is well organized.

### Types and files

- Keep one top-level type per file, named after the file. Independently meaningful records, DTOs, interfaces, and enums also have their own named files. Do not collect unrelated types in generic `Contracts` or `Models` files.
- Keep small, consumer-specific data shapes and component prop types beside their consumer.

### Asynchronous work

- Never block on asynchronous work (`.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, or an equivalent).
- Every task or promise has an owner: it is awaited, returned, or deliberately observed with its failures handled. No fire-and-forget work with unobserved exceptions.
- Run independent operations in parallel when useful. Keep operations sequential when they depend on earlier results, permissions, or state changes.

### Tooling

- A rule that a tool can check is enforced by that tool (`.editorconfig`, analyzers, ESLint, Prettier). The text explains why and gives the example; the tool makes it stick.
- The shared configuration files carry the header "Generated from Standards. Edit it there." Do not edit them in a project repository; change `Standards` and run its sync script.
- Line endings are LF in every repository, enforced by `.gitattributes` (`* text=auto eol=lf`) and `end_of_line = lf` in `.editorconfig`.
<!-- END shared:general -->

<!-- BEGIN shared:csharp (generated from Standards/agents/csharp.md; edit it there) -->
## C# rules

These rules apply to handwritten C# production code and tests. Generated sources keep their generator's layout, naming, and syntax. Apply them to new and touched code and to the tests of the touched feature; do not rename or reformat unrelated code as part of a focused change.

### Naming

- Follow [Microsoft's C# identifier naming conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/identifier-names), subject to the explicit rules in this file.
- Use `PascalCase` for types, namespaces, public and protected members, methods, properties, events, enum members, and constants. Flag enums use plural names; other enums use singular names.
- Use `camelCase` for parameters, local variables, and class or struct primary-constructor parameters. Positional record parameters use `PascalCase` because they define public properties.
- Prefix private or internal non-constant fields with `_` (`_camelCase`, for example `_trackRepository`). Do not prefix properties, parameters, or local variables with underscores, and do not use two consecutive underscores in handwritten identifiers. The underscore prefix is for fields, not properties.
- Name event handlers `OnXClicked`-style (`On` plus the subject and event).
- Name boolean parameters descriptively, and pass boolean values as named arguments so the call site explains the meaning of `true` or `false`:

  ```csharp
  await storage.GetUploadUrlAsync(bucket, key, contentType, expirationTime, preventOverwrite: true, cancellationToken);
  ```

### Namespaces and files

- Declare namespaces with traditional brace-delimited syntax (`namespace X { }`), never file-scoped `namespace X;`.
- The namespace equals the folder path under the project root namespace, and each file has one top-level type named after the file.
- Records, DTOs, interfaces, and enums that are independently meaningful have their own named files. Each enum is in its own named file in the appropriate layer and feature folder.
- Multiple types in one file need a strong, concrete cohesion reason. A private nested helper or implementation type, or a test double, may stay with its sole consumer only when it has no independent responsibility. Explain other exceptions in a concise comment or architecture document; small size or shared feature membership is not sufficient justification. Framework-required partial classes follow their framework layout and are not split manually.
- Order `using` directives with `System` namespaces first, then packages, then project namespaces. Do not leave unused directives.

### Comparisons and conditions

- Compare values and `null` explicitly with `==` and `!=`, combining conditions with `&&` and `||` and adding parentheses to make grouping clear. Never use `is`, `is not`, `is null`, `is not null`, property patterns such as `is { } value` or `is not { } value`, value or type patterns, or other pattern-matching shortcuts in conditions. Avoid constant, negated, relational, or property patterns as a shortcut for ordinary comparisons.
- Express any required type inspection or conversion explicitly, with casts, `as` plus an explicit `null` comparison, or type APIs. Declare a variable and compare it explicitly instead of a pattern:

  ```csharp
  // Wrong
  if (_collection?.Playlist is not { } playlist)
      return;

  // Right
  var playlist = _collection?.Playlist;
  if (playlist == null)
      return;
  ```

  ```csharp
  if (command.Type != OperationType.Start
      && command.Type != OperationType.TakeOver
      && state.ActiveDeviceId != command.DeviceId)
      return Error.Conflict(description: "Another device owns the operation.");
  ```

  ```csharp
  if (request.Context == null)
      return Error.Validation(description: "A context is required.");

  if (request.Context != null)
      Resolve(request.Context);
  ```

- `switch` over enum values may dispatch operations, using explicit enum members rather than string literals. Keep branches as readable blocks; do not compress validation and mutations into one line.

### Closed sets as enums

- A property named `Type` or `Mode` must not be a string when the application controls all its valid values. Strings and string constants still permit invalid values and give no compiler-checked dispatch.
- Keep each enum in its own named file, and give unrelated concepts their own enum.
- An enum declaration alone does not validate deserialized input: validate enum values received from clients or external data, including undefined numeric values and invalid defaults.
- When replacing a string contract with an enum, preserve the existing wire values through explicit serialization or boundary mapping, update the OpenAPI document, and regenerate client types. Do not silently change a string API into a numeric API or reinterpret persisted values.

```csharp
public enum OperationType
{
    Unknown = 0,
    Start = 1,
    TakeOver = 2
}
```

```csharp
ErrorOr<Success> result = command.Type switch
{
    OperationType.Start => Start(state, command),
    OperationType.TakeOver => TakeOver(state, command.DeviceId),
    _ => Error.Validation(description: "Unknown operation type.")
};
```

### Nullability

- Treat nullable reference types as an enforced contract (`Nullable` is enabled and nullable warnings are errors). Do not silence them with `!`.
- Required data is non-nullable; `null` means real absence (see the general data modeling rules).
- A request with a discriminator and many mutually exclusive optional properties permits invalid combinations. Split it into specific operation payloads with a small envelope containing the shared metadata.
- Example: a playback envelope contains command id, expected version, device id, and an operation. A `Next` operation requires an expected entry id; it does not contain nullable shuffle, repeat, or playlist fields. `Start` uses a specific context and an explicit selection (`Beginning`, `Track`, or `SourceItem`). Context variants require only their real data: a playlist id, a library sort, or an ordered selection. Settings contain explicit `Repeat` or `Shuffle` changes with their required values. `Checkpoint` requires a position and a playing state; `Seek` and `SetPlaying` represent those individual changes.
- Keep `null` where it expresses real absence: an empty queue has no current entry or active device, a standalone queue entry has no source-playlist occurrence, a lookup can find no row. Do not mechanically replace these cases with empty GUIDs, empty strings, zero values, fabricated objects, or null-forgiving assertions.
- Compatibility adapters may translate an older optional wire format into the specific internal model, but must not recreate the generic nullable record in application code. Preserve valid wire behavior, regenerate OpenAPI clients, and test both invalid combinations and supported compatibility paths.
- Do not use tuples such as `(string Name, int Count)`, named or unnamed, for parameters, return values, fields, locals, or collection elements. Use a `record`, or a nested record when only one type needs it, so the values have a name and a type that can evolve.

### Statement bodies, members, and syntax

- Never put a statement body on the same line as its header. This applies to `if`, `else`, `for`, `foreach`, `while`, `using`, `lock`, methods (including `void` methods), and lambdas with block bodies. Put the body on the next line, indented, even when it is a single statement.
- A single statement is written without braces, on the next line. Use a block when the body has several statements. Never collapse loops or multi-branch conditionals onto one line, and do not hide branching in nested conditional expressions.

  ```csharp
  // Wrong
  if (request.UserId == Guid.Empty) return Error.Validation(description: "A user is required.");
  foreach (var item in items) collection.Add(item);
  if (track == null) return;

  // Right
  if (request.UserId == Guid.Empty)
      return Error.Validation(description: "A user is required.");

  foreach (var item in items)
      collection.Add(item);

  if (track == null)
      return;
  ```

- Leave one blank line between the members of a type: fields, events, properties, constructors, and methods, including the members of an interface. Do not stack member declarations on consecutive lines:

  ```csharp
  // Wrong
  public interface IMediaPlayback : IDisposable
  {
      event Action? Ended;
      void Pause();
      void Resume();
  }

  // Right
  public interface IMediaPlayback : IDisposable
  {
      event Action? Ended;

      void Pause();

      void Resume();
  }
  ```

- Avoid target-typed `new()`. Write the type explicitly: `new List<Track>()` or `var tracks = new List<Track>();`, not `List<Track> tracks = new();`.
- Omit the `private` modifier: members of a class are private by default. Write access modifiers only when they change the visibility (`public`, `internal`, `protected`), and do not add redundant modifiers for style alone.

### Parameters

- Do not use optional parameters (`= default`, `= null`, `= 0`, and so on). Every parameter is required and every caller passes it explicitly.
- Do not make a parameter nullable when a plain value already expresses "none". For example, take `double previewDurationSeconds` and pass `0` when there is no preview, rather than `double? previewDurationSeconds = null`. Use a nullable type only when `null` and every possible value mean different things.
- A `CancellationToken` is always a required parameter: never declare `CancellationToken cancellationToken = default`, so every caller has to pass one on purpose.

```csharp
// Wrong
Task PlayAsync(Uri streamUri, double? previewDurationSeconds = null, CancellationToken cancellationToken = default);

// Right
Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken);
```

### Asynchronous code

- Accept and propagate a `CancellationToken` through every asynchronous call.
- Avoid `async void`: an exception thrown from it cannot be awaited or caught by the caller and can crash the process. Return `Task` or `ValueTask` instead. Use `async void` only when the signature leaves no choice, such as a framework event handler or an `ICommand.Execute` implementation, and then catch and report every exception inside it. Asynchronous commands must capture their exceptions.
- Do not block on tasks (`.Result`, `.Wait()`, `.GetAwaiter().GetResult()`), and do not leave a task unobserved. Never start fire-and-forget work without owning its failures.
- Do not add `ConfigureAwait(false)` by default. ASP.NET Core has no synchronization context, and UI continuations must resume on the UI thread. Use it only in library code that is explicitly independent of any context.
- Read the current time through an injected `TimeProvider`, not `DateTime.Now`, `DateTime.UtcNow`, or `DateTimeOffset.UtcNow`, so tests control time.

### Dependencies and logging

- Receive dependencies through constructor injection (primary constructors are fine). Do not use service locators or static mutable singletons.
- Log through `ILogger<T>` with structured templates (`"Playlist {PlaylistId} not found"`), at the levels described in the general logging rules. Replace `System.Diagnostics.Debug.WriteLine` and `Console.WriteLine` diagnostics when you touch code that uses them.

### Separating code into blocks

`dotnet format` normalizes whitespace but does not decide which statements belong together. The general block rules apply; in C#:

- Leave a blank line after the closing `}` of a block (`if`, `foreach`, `using`, `try`, and so on) when another statement follows in the same scope.
- Break long argument lists, conditions, object initializers, collection expressions, and LINQ chains across lines, one argument or clause per line, when a line passes about 120 characters or when that makes the parts easier to read.

```csharp
// Wrong
public async Task<PlaylistWriteResult> RenamePlaylistAsync(Guid playlistId, string title, CancellationToken cancellationToken)
{
    var trimmedTitle = title.Trim();
    if (trimmedTitle.Length == 0)
        return PlaylistWriteResult.Invalid(UiText.PlaylistTitleRequired);
    var playlist = await _api.Playlists.GetAsync(playlistId, cancellationToken);
    if (playlist == null)
        return PlaylistWriteResult.NotFound;
    playlist = playlist with { Title = trimmedTitle }; await _api.Playlists.ChangeAsync(playlist, cancellationToken);
    _store.Replace(playlist);
    return PlaylistWriteResult.Saved(playlist);
}

// Right
public async Task<PlaylistWriteResult> RenamePlaylistAsync(Guid playlistId, string title, CancellationToken cancellationToken)
{
    var trimmedTitle = title.Trim();
    if (trimmedTitle.Length == 0)
        return PlaylistWriteResult.Invalid(UiText.PlaylistTitleRequired);

    var playlist = await _api.Playlists.GetAsync(playlistId, cancellationToken);
    if (playlist == null)
        return PlaylistWriteResult.NotFound;

    playlist = playlist with { Title = trimmedTitle };
    await _api.Playlists.ChangeAsync(playlist, cancellationToken);
    _store.Replace(playlist);

    return PlaylistWriteResult.Saved(playlist);
}
```

The types in the example are illustrative, not existing APIs. The example separates input and validation, loading, the change, and the result. Do not add meaningless intermediate variables just to copy its shape.

A second example, for a handler that loads, checks existence, checks ownership, applies changes, saves, and returns:

```csharp
// Wrong
public async ValueTask<ErrorOr<Success>> Handle(ChangePlayListCommand command, CancellationToken cancellationToken)
{
    var playList = await database.PlayLists.FirstOrDefaultAsync(item => item.Id == command.PlayListId, cancellationToken);
    if (playList == null)
        return Error.NotFound();
    if (playList.OwnerId != command.UserId)
        return Error.Forbidden();
    playList.Title = command.Title; playList.Description = command.Description;
    await database.SaveChangesAsync(cancellationToken);
    return Result.Success;
}

// Right
public async ValueTask<ErrorOr<Success>> Handle(ChangePlayListCommand command, CancellationToken cancellationToken)
{
    var playList = await database.PlayLists.FirstOrDefaultAsync(
        item => item.Id == command.PlayListId,
        cancellationToken);

    if (playList == null)
        return Error.NotFound();

    if (playList.OwnerId != command.UserId)
        return Error.Forbidden();

    playList.Title = command.Title;
    playList.Description = command.Description;

    await database.SaveChangesAsync(cancellationToken);

    return Result.Success;
}
```

The second example is illustrative and leaves out the logging and error handling that real code requires.

### Tests

- Tests follow the same C# rules as production code, including one type per file and brace-delimited namespaces.
- Write tests with xUnit v3: `[Fact]` for one behavior and `[Theory]` with `[InlineData]` for a table of cases. Name methods with a short English sentence that describes the behavior.
- Tests are deterministic. Do not use `Thread.Sleep` or real delays to wait for work, and do not depend on the real network unless the test is an explicit integration test.
- A test that depends on wall-clock time must assert only what that time cannot change.

### Review before completing a change

- Check whether each string discriminator represents a closed set that needs an enum, and check command dispatch, state transitions, and filters for repeated string literals.
- Check conditions for `is` or `is not`, including null checks and hidden property patterns.
- Check that no body shares a line with its header, that type members are separated by blank lines, and that boolean values use named arguments.
- Reread every touched method as a whole: each logical step is its own block, separated by one blank line, with one statement per line.
- Check for optional parameters, including `CancellationToken cancellationToken = default`.
- Check that enum validation, wire serialization, and persisted values remain compatible.
- For each nullable or optional field, identify what its absence means. If it only means "another operation does not use this", split the model instead. Check required inputs, partial-change semantics, and defaults for hidden sentinels or fabricated values.
- Check C# identifiers for the correct member casing and private field prefixes.
- Apply the rules to the touched feature and its tests; do not treat existing violations as a precedent for new code.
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

- Run `bash Scripts/verify.sh` before finishing a change. CI (Gitea Actions, `.gitea/workflows/ci.yml`) runs the same script on every push to `master` and on every pull request. It checks out Standards into `_standards` using the `MUSIFY_IC_STANDARDS_TOKEN` secret (a token with read access to the Standards repository, needed because the repository is private); without the secret the sync check is skipped with a message and the rest still runs.
- The script runs, in order, and reports every failed step at the end: `sync.mjs --check` for this repository; `dotnet format whitespace` and `dotnet format style --severity warn` with `--verify-no-changes` on `Musify.slnx`; `dotnet build Musify.slnx`; and `dotnet test --solution Musify.slnx`. `Musify.Api.Tests` and `Musify.Infrastructure.Tests` use Testcontainers, so they run only when `docker info` succeeds; otherwise the other test projects run and the skipped ones are listed.
- After a change in `Standards`, run `node ../Standards/scripts/sync.mjs` (without `--check`) to update the generated files.
- For backend code changes, restore and build `Musify.slnx`, then run its relevant test projects.
- Update OpenAPI and operational documentation when routes, configuration, migrations, ports, or health behavior change.
- Document required runtime configuration without including real credentials.

<!-- BEGIN shared:version-control (generated from Standards/agents/version-control.md; edit it there) -->
## Version control

- Do not add an AI `Co-Authored-By` trailer, or any other AI attribution line, to commit messages or pull request descriptions. Commits carry only the human author.
- Write commit messages in English. Make one logical change per commit.
- Do not bypass hooks or verification (for example `--no-verify`).
- Change only files that belong to the task. Leave unrelated modified files untouched and unstaged.
<!-- END shared:version-control -->
