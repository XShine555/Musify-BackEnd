# C# value modeling and comparisons

These rules apply to handwritten backend production code and tests. They are general conventions, not exceptions limited to PlayBack. Generated sources retain their generator's layout and syntax.

## C# identifier naming

Follow [Microsoft's C# identifier naming conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/identifier-names), subject to the explicit project rules in `AGENTS.md`.

- Use `PascalCase` for types, namespaces, public and protected members, methods,
  properties, events, enum members, and constants. Flag enums use plural names;
  other enums use singular names.
- Use `camelCase` for parameters, local variables, and class or struct
  primary-constructor parameters. Positional record parameters use `PascalCase`
  because they define public properties.
- Prefix private or internal non-constant fields with `_`, for example `_trackRepository`.
- Do not prefix properties, parameters, or local variables with underscores.
  Do not use two consecutive underscores in handwritten identifiers.
- Keep the existing project rule that redundant `private` modifiers are omitted. Generated files retain their generator's naming conventions.

Apply this convention to new and touched handwritten C# declarations. Avoid repository-wide renames when unrelated code is not part of the task.

## Model closed sets with enums

Use an enum when a value selects from a finite, application-defined set: operation types, states, modes, sources, placements, and similar discriminators. A property named Type or Mode must not be a string when the application controls all its valid values.

Give different concepts their own enum. Do not reuse a generic enum for unrelated operations, states, or modes. Keep each enum in its own named file in the appropriate existing layer and feature folder.

Do not replace an enum with string constants or a collection of allowed strings. Those approaches still permit invalid values and do not provide compiler-checked dispatch. Reserve strings for actual text, identifiers, or externally open-ended values. Map external text to typed values at a clearly defined boundary.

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

Validate enum values received from clients or external data, including undefined numeric values and invalid defaults. An enum declaration alone does not validate deserialized input. When replacing string contracts with enums, preserve the existing wire values through explicit serialization or boundary mapping, update OpenAPI, and regenerate client types. Do not silently change a string API into a numeric API or reinterpret persisted values.

## Use explicit equality and inequality

Use `==` and `!=` for value and null comparisons. Combine conditions with `&&` and `||`, adding parentheses to make grouping clear. Do not use `is`, `is not`, or value/type patterns in handwritten conditionals. Express any required type inspection or conversion explicitly, using appropriate casts or type APIs instead of a pattern.

```csharp
if (command.Type != OperationType.Start
    && command.Type != OperationType.TakeOver
    && state.ActiveDeviceId != command.DeviceId)
{
    return Error.Conflict(description: "Another device owns the operation.");
}
```

```csharp
if (request.Context == null)
{
    return Error.Validation(description: "A context is required.");
}

if (request.Context != null)
{
    Resolve(request.Context);
}
```

Avoid constant, negated, relational, or property patterns as a shortcut for ordinary comparisons. Enum switches may dispatch operations, using explicit enum members rather than string literals. Keep branches as readable blocks; do not compress validation and mutations into one line.

## Keep simple conditionals concise and boolean arguments clear

Write a simple `if` without an `else` on one line when its body is exactly one
statement and that statement fits on the same line. Use braces when the body has
multiple statements or needs multiple lines. Keep loops and multi-branch
conditionals in explicit blocks.

Give boolean parameters descriptive names that communicate their meaning.
Pass boolean arguments using the parameter name so the call site explains the
meaning of `true` or `false`.

```csharp
if (request.UserId == Guid.Empty) return Error.Validation(description: "A user is required.");

await storage.GetUploadUrlAsync(bucket, key, contentType, expirationTime, cancellationToken, preventOverwrite: true);
```

## Null represents meaningful absence

Required data is non-nullable by default. A field must not become nullable just because another operation does not use it. A request with a discriminator and many mutually exclusive optional properties hides its invariants and permits invalid combinations. Split it into specific operation payloads, with a small envelope containing shared metadata.

For example, a playback envelope contains command ID, expected version, device ID and an operation. A Next operation requires an expected entry ID; it does not contain nullable shuffle, repeat or playlist fields. Start uses a specific context and an explicit selection (Beginning, Track or SourceItem). Context variants require only their real data: a playlist ID, a library sort, or an ordered selection. Settings contain explicit Repeat or Shuffle changes, with their required values. Checkpoint requires a position and playing state; Seek and SetPlaying represent those individual changes.

Keep null where it expresses real absence. An empty queue can have no current entry or active device. A standalone queue entry can have no source-playlist occurrence. A lookup can find no row. Document this meaning when it is not obvious. Do not mechanically replace these cases with empty GUIDs, empty strings, zero values, fabricated objects or null-forgiving assertions.

Use actual domain defaults only when the default is a defined behavior, such as starting without shuffle. Empty collections represent actual empty data, not missing mandatory input. Partial updates must distinguish an unchanged value from one explicitly cleared; use specific changes or variants rather than making every property nullable.

Validate incoming data at the boundary. Missing or null required constructor parameters must fail validation. Compatibility adapters may translate an older optional wire format into the specific internal model, but must not recreate the generic nullable record in application code. Preserve valid wire behavior, regenerate OpenAPI clients, and test both invalid combinations and supported compatibility paths.

## Review before completing a change

- Check whether each string discriminator represents a closed set that needs an enum.
- Check command dispatch, state transitions and filters for repeated string literals.
- Check conditions for `is` or `is not`, including null checks and hidden property patterns.
- Use a single-line `if` for a one-line body and named arguments for boolean values.
- Check that enum validation, wire serialization and persisted values remain compatible.
- For each nullable or optional field, identify what its absence means. If it only means "another operation does not use this", split the model instead.
- Check required inputs, partial-change semantics and defaults for hidden sentinels or fabricated values.
- Check C# identifiers for the correct member casing and private field prefixes.
- Apply the rules to the touched feature and its tests; do not treat existing violations as a precedent for new code.
