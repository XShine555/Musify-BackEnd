# Co-authors

Tracks and playlists can have co-authors: users who edit the resource like the owner but cannot delete it, manage co-authors or remove the owner. A user becomes a co-author through an invitation that they accept or reject from their [notifications](notifications.md).

## Roles and permissions

| Action | Owner | Accepted co-author | Pending invitee |
|---|---|---|---|
| Edit title, genres, name, description, picture | Yes | Yes | No |
| Add or remove playlist tracks | Yes | Yes | No |
| View and play a private playlist | Yes | Yes | No |
| Change playlist visibility | Yes | No (403, unless the value is unchanged) | No |
| Delete the track or playlist | Yes | No | No |
| Invite co-authors or cancel invitations | Yes | No | No |
| Remove a co-author | Yes | Only themself (leave) | No |
| Change or remove the owner | Administrator only | Never | Never |

The owner is never stored in the co-author tables. Invitations cannot target the owner, an existing co-author or an existing invitee.

All checks live in `TrackAccess` and `PlayListAccess` (`Services` of each feature): `IsOwner`, `CanEditAsync`, `CanViewAsync` (playlists) and `GetRole`. Handlers do not compare owner ids themselves.

## Model

`TrackCoAuthor` and `PlayListCoAuthor` are separate tables so both have real foreign keys: `Id`, resource id, `UserId`, `InvitedByUserId`, `Status` (`CoAuthorStatus`: `Pending`, `Accepted`), `InvitedAt`, `AcceptedAt`. There is a unique index per `(resource, user)`, `Cascade` when the resource is deleted and `Restrict` towards `User`. Rejecting, cancelling, leaving and removing delete the row.

The number of co-authors per resource, pending invitations included, is limited by the `CoAuthor` section:

| Key | Default | Meaning |
|---|---|---|
| `MaximumPerResource` | 10 | Co-authors plus pending invitations per track or playlist (1 to 100). |

In Docker use `CoAuthor__MaximumPerResource`. The section is read by the API.

## Invitation flow

1. The owner calls `POST /<resource>/{id}/co-authors` with `{ "userId": ... }` (number or decimal string). A pending row is created and the invitee gets `CoAuthorInvitationReceived`.
2. The invitee accepts (`.../co-author-invitation/accept`) or rejects (`.../co-author-invitation/reject`). Acceptance sets `Accepted` and notifies the owner (`CoAuthorInvitationAccepted`). Rejection deletes the row and notifies the owner (`CoAuthorInvitationRejected`).
3. `DELETE /<resource>/{id}/co-authors/{userId}` covers three cases through one use case (`RemoveTrackCoAuthor`, `RemovePlayListCoAuthor`): the owner cancels a pending invitation (the invitation notification is withdrawn, nobody is notified), the owner removes an accepted co-author (the co-author gets `CoAuthorRemoved`), or a co-author leaves (the owner gets `CoAuthorLeft`). Any other caller gets 403, and the owner id is never a valid target (404).

Errors: 404 for a missing resource, user or invitation, 403 when the caller lacks the permission, 409 for a duplicate invitation, a reached limit or an invitation that was already accepted, 400 for inviting the owner or an invalid body. Two simultaneous answers to one invitation, or an answer while it is removed, only save once: the second gets 409, or 404 when the co-author no longer exists.

## Routes

The same routes exist under `/tracks/{trackId}` and `/playlists/{playlistId}`. Every route requires authentication.

| Route | Purpose |
|---|---|
| `GET .../co-authors` | Co-authors and pending invitations with their status. Owner and accepted co-authors only (403 otherwise). |
| `POST .../co-authors` | Invite a user (201). |
| `DELETE .../co-authors/{userId}` | Cancel, remove or leave (204). |
| `POST .../co-author-invitation/accept` | Accept the invitation of the caller. |
| `POST .../co-author-invitation/reject` | Reject the invitation of the caller (204). |

## As if it were theirs

- Accepting a track invitation adds the co-author's `UserHasTrack` row, so the track appears in their library, mixes and genres. Leaving or being removed deletes only that row.
- `GET /tracks/users/{userId}` and `GET /playlists/users/{userId}` include the accepted co-authored items. A private playlist is returned only when the requester is that same user (`GetPlayListsByUserIdQueryHandler` applies the rule, whatever `onlyPublic` says).
- `GET /playlists/{id}`, its cover, its tracks and the playback context of a private playlist are available to accepted co-authors.
- `GET /tracks` lists each library track once even when several users have it in their library.

Responses gain two additive fields: `coAuthors` (accepted only, `userId` as a decimal string plus `name`) and `role`, the role of the requester on the resource (`Owner`, `CoAuthor` or `None`, `None` when anonymous). `TrackResponse` maps the user id through the mapper. `PlayListApplicationResponse` is still returned directly, so its co-author `userId` is written as a string through `JsonNumberHandling.WriteAsString`. In lists that have no requester of their own (`/users/{id}/listening-history`, `/users/{id}/last-listened-track`, liked tracks), the role is computed for the user in the route or query.

## Pictures

Picture storage paths use the id of the resource owner, not of the uploader, so a co-author upload lands in the owner folder. The upload intent is still validated against the uploader.

## Administration

Administrators never add co-authors. They can cancel an invitation or remove a co-author with `POST /admin/tracks/{trackId}/co-authors/{userId}/removal` and `POST /admin/playlists/{playlistId}/co-authors/{userId}/removal` (body `{ "reason": "..." }`), which write an `AdminChange.CoAuthorRemoved` activity row and notify a removed co-author. `GET /admin/tracks` and `GET /admin/playlists` expose the accepted co-authors. When an administrator transfers a playlist to a user who is a co-author or invitee, that row is deleted in the same save. See [administration.md](administration.md).

## Migration

`AddCoAuthors` creates `TrackCoAuthors` and `PlayListCoAuthors` with their indexes. It is additive. Apply it with the new API; old versions ignore the tables, but they would also ignore co-authors.
