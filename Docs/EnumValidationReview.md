# Enum validation review

Reviewed every handwritten backend `Enum.IsDefined` call before making changes. There are 10 calls; five duplicate existing guarantees and five validate untrusted or directly constructible values. An enum declaration alone does not guarantee a valid underlying value.

The findings below record the original review. The subsequent playback cleanup removed the flat-command adapter and its two enum checks. Only typed operation envelopes are now accepted; flat-format tests verify rejection.

## Decisions and implementation plan

| File / section | Existing check | Decision | Reason / verification |
| --- | --- | --- | --- |
| `Core/Musify.Application/PlayBack/Services/PlayBackQueue.cs`, UpdateSettings | `change.Type` | Remove | Supported setting records return fixed discriminators; this check does not validate their payloads. Keep repeat-payload validation and the separate validate/apply loops so an invalid change cannot partially mutate state. |
| Same method | `RepeatPlayBackSetting.Repeat` | Keep | Direct application calls can construct `(RepeatMode)99` despite strict HTTP JSON conversion. Existing and targeted tests verify rejection before mutation. |
| `Core/Musify.Application/PlayBack/Services/PlayBackContextResolver.cs`, ResolveAsync | `context.Type` / None guard | Remove | Concrete contexts return fixed discriminators. ResolveSourceAsync already has the same validation-error fallback for unsupported types, including None. Test the fallback directly. |
| `Core/Musify.Application/PlayBack/Services/PlayBackService.cs`, ReadState | Stored `session.Repeat` | Remove duplicate guard | ToApplicationRepeatMode already explicitly maps the supported values and rejects everything else. Keep the existing stored-data exception/message in that mapping's fallback. Test malformed persisted data through GetAsync. |
| Same file, ReadContext | Stored `session.ContextType` | Remove duplicate guard | Context construction already uses a switch with a throwing fallback. Unknown values and incomplete fields still fail. |
| Same file, ReadContext | Stored `session.ContextLibrarySort` | Remove duplicate guard | ToApplicationLibrarySort rejects unsupported values when a library context actually uses this field. Unused sort metadata on other context types does not need validation. Test invalid library sorts and irrelevant sort metadata. |
| `Hosts/Musify.Api/PlayBack/LegacyPlayBackCommandAdapter.cs`, ReadOperation | Parsed legacy command type | Keep | TryParse accepts undefined numeric strings. The canonical-name comparison alone does not reject an undefined number because ToString returns that same number. This boundary normalizes case and validates legacy names before dispatch. |
| Same file, ReadContext | Parsed legacy context type | Keep | Same numeric-string case; retain strict boundary validation and compatibility behavior. |
| `Hosts/Musify.Api/Endpoints/TrackEndpoints.cs`, GetTracks | Parsed genre query | Keep | Query input is a string; TryParse alone accepts undefined numbers. There is no prior enum validation here. |
| `Core/Musify.Infrastructure/MassTransit/Consumers/ProcessingSlipFaultConsumer.cs`, Consume | Parsed workflow kind | Keep | Dynamic broker metadata can contain undefined numeric values. Parsing alone is insufficient; an existing test covers `999`. |

1. Remove only the five duplicate checks, preserving current user edits and the requested next-line, brace-free single-statement style.
2. Retain rejecting switch fallbacks at persistence boundaries and the meaningful payload/input checks.
3. Add regression coverage for invalid stored enums, unsupported context fallback, atomic settings validation and legacy numeric/unknown names.
4. Restore/build the complete backend and execute the relevant tests. Preserve and report existing unrelated playback failures rather than changing their logic.

No new enum-validation helper, runtime dependency, enum value, serialization contract or schema change is needed. Verification results are recorded below when implementation is complete.

## Verification

Completed:

- Removed five duplicate `Enum.IsDefined` calls; five meaningful input checks remain. No replacement enum-validation helper was introduced.
- Kept stored repeat/library-sort error messages in their mapping fallbacks. Unknown stored context types still fail through the context-construction switch. Sort metadata is validated only for library contexts that consume it.
- Restored and built `Musify.slnx`: 0 errors, 25 existing ImageSharp NU1902/NU1903 advisory warnings; no C# or nullable warnings introduced.
- Application: **20/20** targeted tests passed (`RepeatModeTests` and `PlayBackEnumValidationTests`). These cover direct invalid repeat values, validation before mutation, invalid persisted repeat/context/sort values, valid mappings and the resolver fallback.
- API: **20/20** `PlayBackCommandReaderTests` passed. Undefined numeric strings, defined numeric strings, unknown/None/combined legacy names are rejected; case-insensitive valid legacy names were supported at the time of this review. That compatibility path has since been removed.
- Infrastructure: **10/10** `ProcessingSlipFaultConsumerTests` passed, including rejection of undefined numeric broker metadata.
- All 50 selected tests ran through the existing xUnit executable runner. The full suites and live RabbitMQ integration were not rerun for this focused change; no transport/contract behavior was modified.
- Build, restore, test logs and TRX results are in the ignored `artifacts/EnumValidation/` directory.

All planned work is complete. Existing unrelated playback version handling and other working-tree edits were preserved.
