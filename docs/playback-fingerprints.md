# Playback command fingerprints

A playback receipt is keyed by user id and command id. Its fingerprint detects reuse of a command id with different content. It is computed from typed command values, independent of HTTP DTOs, JSON settings, C# names and enum ordinals.

## Format

The stored value is `v1:<SHA-256>`, `v2:<SHA-256>` or `v3:<SHA-256>` (64 uppercase hex characters). The hash covers the canonical bytes below, starting with the token `musify.playBack.command/v1`, `/v2` or `/v3` (the capital `B` is part of the token).

Version 2 is used only by Settings commands with more than one change, so every ordered change is hashed. Version 3 is used by `Clear` and by `Insert` at the `end`, whose meaning changed when the queue was divided into sections. Everything else uses version 1. A stored fingerprint that does not match, including an old ambiguous version 1 one, never authorizes a replay: the retry receives the command-id conflict response.

## Primitive encoding

- Tokens: UTF-8 bytes preceded by their length as a signed 32-bit little-endian integer. The literals are persistent identifiers, not enum names.
- GUIDs: 16 bytes, big-endian, no length prefix.
- Expected version: signed 64-bit little-endian integer.
- Collection counts: signed 32-bit little-endian integers, then the items in their supplied order. Lists are never sorted or deduplicated.
- Booleans: one byte, 0 or 1.
- Positions: IEEE-754 binary64, little-endian, with negative zero normalized to zero. Nonfinite and negative values are rejected.

## Envelope and operations

The envelope writes the format token, command id, expected version, device id, then the operation. The user is part of the receipt key, not the payload. Fields follow in the order below, with no implicit optional fields.

| Operation | Token | Following values |
| --- | --- | --- |
| Start | `start` | Context, start selection, shuffle boolean |
| TakeOver | `take-over` | None |
| Insert | `insert` | Context, placement token (`next` or `end`) |
| Next | `next` | Expected entry GUID |
| Ended | `ended` | Expected entry GUID |
| Previous | `previous` | None |
| Select | `select` | Entry GUID |
| Remove | `remove` | Entry GUID |
| Move | `move` | Entry GUID, before-entry GUID |
| MoveToEnd | `move-to-end` | Entry GUID |
| Clear | `clear` | None |
| Settings | `settings` | Change count, then each setting |
| Checkpoint | `checkpoint` | Expected entry GUID, position, playing boolean |
| Seek | `seek` | Expected entry GUID, position |
| SetPlaying | `set-playing` | Expected entry GUID, playing boolean |
| Transfer | `transfer` | Target device GUID |

- Contexts: `playlist`, `album`, `mix` or `track` followed by the context GUID; `favorites` with no payload; `library` followed by `title` or `newest`; `selection` followed by the count and the ordered track GUIDs (duplicates kept).
- Start selections: `beginning` (no payload), `track` plus a track GUID, or `source-item` plus a source-item GUID.
- Settings: `shuffle` or `autoplay` plus a boolean, or `repeat` plus `off` or `track`.
- Unsupported operations, contexts, selections and settings are rejected rather than encoded as numbers.

## Changing the format

Fixed expected hashes cover every operation and variant, computed independently from this specification. Changing a token, field order, primitive encoding or command meaning needs a new format version and updated fixtures. Renaming or reordering C# enums, or refactoring API DTOs, must not change the format.
