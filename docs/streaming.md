# Audio streaming

Audio plays without its bytes passing through the API. The API issues a short-lived permission (a stream ticket) and the gateway serves the bytes from SeaweedFS.

## Format

Each track is transcoded to AAC files (`+faststart` so range seeking works) under `Tracks/ProcessedAudios/{AudioFolderName}/`: `audio.m4a` and, depending on the source, `audio-low.m4a` and `audio-high.m4a` (see [media-processing.md](media-processing.md)). The stream endpoint always returns `audio.m4a`, downloaded with HTTP range requests; the client cannot choose a quality yet.

## Flow

1. `GET /tracks/{id}/stream` (authenticated, or anonymous when enabled) returns the audio URL, a ticket and its expiry.
2. The player requests the URL with `?t=<ticket>` or an `X-Stream-Ticket` header.
3. The gateway validates the ticket and proxies the filer, rewriting `/media/{key}` to `/buckets/{bucket}/{key}`. Range and seek work (`206`).

## The ticket

An RS256 JWT. The API signs it with the private key and the gateway only has the public key, so a compromised gateway cannot mint permissions. Claims: `sub`, `prefix` (the track's folder), audience, issuer, and an expiry of about one hour. It is scoped to one track, so playing another track needs a new ticket.

The gateway checks the signature, audience, issuer and expiry, and that the requested key starts with the ticket's `prefix`. No ticket gives 401 and a key outside the prefix gives 403. It strips `?t=` before proxying, so the ticket never reaches the filer's logs.

## Known gaps

- Any authenticated user can request a ticket for any track (to restrict by ownership or visibility).
- The prefix check is a literal `StartsWith`; consider hardening it against `..` traversal.

## Anonymous listening

- `PlayBack:AllowAnonymousListening` allows unauthenticated stream requests. When off, the endpoint returns 401.
- `PlayBack:AnonymousFragmentSeconds` sets the preview length; zero means unlimited.
- Anonymous responses carry `previewDurationSeconds` and a null `listenId`, and create no listening history, sessions or queue entries.
- The gateway also caps the bytes of an anonymous ticket (estimated from `EstimatedAudioBytesPerSecond`), so playback may end slightly earlier than the preview length. The client's duration limit does not replace this server-side limit.
