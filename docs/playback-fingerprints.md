# Playback command fingerprints

Playback receipts identify a command by user ID and command ID. Their fingerprint detects reuse of that ID with different command content. The application computes it directly from typed command values, independently of HTTP DTOs, JSON settings, reflection metadata, C# type/member names, and enum ordinals.

## Formats

The stored value is `v1:<SHA-256>` or `v2:<SHA-256>`, with a 64-character uppercase hexadecimal digest. SHA-256 covers the canonical byte sequence described below. The version is included in the hashed bytes as the first token: `musify.playBack.command/v1` or `musify.playBack.command/v2`. The capital `B` in `playBack` is part of the existing token and is preserved.

Transfer was added to version 1 as a new operation with its own token; the bytes of every existing operation are unchanged. Version 1 remains unchanged for every operation except Settings commands with more than one change. Those commands use version 2 so every ordered change is included in the fingerprint. Earlier version 1 writers included the full change count but stopped encoding after the first change. Their receipts cannot distinguish commands that shared the first change, so a retry now computes a version 2 fingerprint and receives the existing command-ID conflict response. There is no compatibility fallback that accepts the ambiguous version 1 fingerprint. The first canonical format replaced the undeployed JSON-based implementation directly; no hash backfill or database migration is needed. Existing development receipts with a different hash continue to receive the existing command-ID conflict response. Implementation does not delete receipts or queues.

## Primitive encoding

- Tokens: UTF-8 bytes preceded by their byte length as a signed 32-bit little-endian integer. The literals below are persistent format identifiers, not values derived from enum names.
- GUIDs: exactly 16 bytes in network/big-endian order, without punctuation or a length prefix.
- Expected version: signed 64-bit little-endian integer.
- Collection counts: signed 32-bit little-endian integers, followed by each encoded item in its supplied order.
- Booleans: one byte, 0 for false and 1 for true.
- Positions: IEEE-754 binary64 bits in little-endian order. Negative zero is normalized to positive zero. Nonfinite and negative positions are rejected. Fractional precision is preserved.

There is no culture-sensitive text formatting. Lists are neither sorted nor deduplicated, including selection track IDs and setting changes.

## Envelope and operations

The envelope writes the format token, command ID, expected version, device ID, then the operation. The authenticated user remains part of the receipt key rather than the fingerprint payload. Operation fields follow the token in the table's exact order; there are no implicit optional fields. Settings operations with zero or one change use the version 1 token and bytes. Settings operations with multiple changes use version 2 and encode every change in order.

| Operation | Stable token | Following values |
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

Contexts write one of `playlist`, `album`, `mix`, or `track` followed by the context GUID; `favorites` has no payload. `library` is followed by a sort token (`title` or `newest`). `selection` is followed by the track count and ordered track GUIDs, preserving duplicates.

Start selections write `beginning` with no payload, `track` followed by a track GUID, or `source-item` followed by a source-item GUID.

Setting changes write `shuffle` followed by a boolean or `repeat` followed by `off` or `track`. Unsupported operation/context/selection/setting values and unsupported sort/placement/repeat enums are rejected rather than encoding their numeric values.

## Receipt semantics and verification

Receipt lookup still precedes queue-version validation. An identical retry is deduplicated even after its expected version becomes stale. Reusing its ID with changed operation data, device ID, or expected version conflicts. Queue changes, receipt insertion and outbox publication retain their existing atomic save. An unknown stored fingerprint cannot match and never authorizes replay.

Fixed expected hashes cover every operation and each context, selection, placement and setting variant. They were computed independently from this byte specification, rather than generated by the production encoder or an HTTP serializer. Additional tests protect collection order/duplicates, metadata identity, culture independence, zero normalization, fractional precision, invalid values, later settings changes, HTTP property order/formatting, changed-payload conflicts and concurrent identical retries against PostgreSQL.

Changes to token values, field order, primitive encoding or command meaning must deliberately introduce a new format version and update these fixed fixtures. Renaming/reordering C# enums or refactoring API DTOs must not change the current format.
