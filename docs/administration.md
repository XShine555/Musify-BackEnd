# Administration

The `/admin` routes give administrators a cross-user view of the catalog, edit and delete content with a recorded reason, and report storage usage. Every route requires the `Administrator` authorization policy: an anonymous request gets 401 and a signed-in user without the role gets 403. The owner routes (`/tracks/{id}`, `/playlists/{id}`, `/albums/{id}`) are unchanged.

## Roles

The `administrator` project role of Zitadel makes a user an administrator. See [authentication.md](authentication.md) for the token claim and the Zitadel setting. The role is also stored in `User.Role` (`Unknown`, `Listener`, `Administrator`) when the token is synced, so `GET /admin/users` can list it. Rows created before the role existed stay `Unknown` until the user signs in again.

## Routes

| Route | Purpose |
|---|---|
| `GET /admin/overview?recentActivityCount=10` | Totals of active tracks, playlists and albums plus the latest activity entries (1 to 50). |
| `GET /admin/tracks?search&ownerUserId&pageNumber&pageSize` | Tracks of every user in any life cycle state. `search` matches the title or the owner name. |
| `GET /admin/playlists?search&pageNumber&pageSize` | Playlists of every user, private ones included. |
| `GET /admin/playlists/{playlistId}/tracks` | Every active track of a playlist in order, without paging, private playlists included. |
| `GET /admin/albums?search&pageNumber&pageSize` | Albums of every user. |
| `GET /admin/albums/{albumId}/tracks` | Every active track of an album in order, without paging. |
| `GET /admin/users?search&pageNumber&pageSize` | Users with their role. |
| `GET /admin/activity?search&pageNumber&pageSize` | Activity log, newest first. `search` matches the resource name, the reason or the actor name. |
| `GET /admin/storage` | Latest storage usage measurement. 404 until the first measurement exists. |
| `PUT /admin/tracks/{trackId}` | Change owner, title, genres and the explicit flag. |
| `PATCH /admin/tracks/{trackId}/image` | Replace the picture of a track. |
| `PATCH /admin/playlists/{playlistId}/image` | Replace the picture of a playlist. |
| `PATCH /admin/albums/{albumId}/image` | Replace the picture of an album. |
| `PUT /admin/playlists/{playlistId}/featured` | Choose the playlist that Home features, or stop featuring it. |
| `PUT /admin/playlists/{playlistId}` | Change owner, name, description, visibility and the complete ordered track list. |
| `PUT /admin/albums/{albumId}` | Change owner, title, description, release year and the complete ordered track list. |
| `POST /admin/tracks/{trackId}/deletion` | Delete a track. |
| `POST /admin/playlists/{playlistId}/deletion` | Delete a playlist. |
| `POST /admin/albums/{albumId}/deletion` | Delete an album. |
| `POST /admin/tracks/{trackId}/co-authors/{userId}/removal` | Remove a co-author or cancel a pending invitation of a track. |
| `POST /admin/playlists/{playlistId}/co-authors/{userId}/removal` | Remove a co-author or cancel a pending invitation of a playlist. |

- Page size is limited to 100 (invalid paging returns 400). Lists use the same page envelope as the rest of the API, and user ids are decimal strings.
- A `PUT` carries every editable field, like the owner routes, and `null` clears an optional one. `ownerUserId` in a track, playlist or album change is required and accepts a number or a decimal string.
- `isExplicit` in a track change is the exception: it was added later, so leaving it out keeps the current value.
- A picture change takes `{ "imageIntentId": "...", "reason": "..." }`. The administrator reserves and uploads the picture with the same `upload-picture` route the owner uses, and the picture is stored under the owner's path.
- `PUT /admin/playlists/{playlistId}/featured` takes `{ "isFeatured": true, "reason": "..." }`. One playlist is featured at a time, so choosing one replaces the previous one. A private playlist is rejected, and one that its owner makes private later stops being served by `GET /playlists/featured`.
- Deletion is a `POST` because `DELETE` has no body. The body is `{ "reason": "..." }`. Tracks and playlists are marked `Removing` and the same `DeleteTrackEvent` or `DeletePlayListEvent` as the owner flow is published, carrying the owner id, so the worker removes them as usual. Albums are removed directly, as in the owner flow, and `DeletePicturesEvent` asks the worker to delete their pictures. A track or playlist that is already being removed returns 409, to its owner too.
- There is no publication state. The owner is editable, and `GET /admin/tracks` and `GET /admin/playlists` also expose the accepted co-authors (`coAuthors`, with `userId` as a decimal string). Administrators can remove co-authors and cancel invitations with a reason, but never add co-authors: that needs the consent of the invitee. See [co-authors.md](co-authors.md).
- The removal routes take the same `{ "reason": "..." }` body as deletion. Removing an accepted co-author also deletes their library entry of the track and notifies them (`CoAuthorRemoved`, actor is the administrator). Cancelling a pending invitation withdraws the invitation notification. A playlist or track owner transfer to a user who is a co-author or invitee deletes that user's co-author row in the same save. A track transfer also gives the new owner a library entry; the previous owner keeps theirs, and the stored audio and picture keys do not change.

## Reason and activity log

Every mutation requires a `reason` (not blank, at most 500 characters). The handler writes an `AdminActivity` row in the same `SaveChangesAsync` as the change, so a change never exists without its log entry. A row holds the actor, the resource kind and id, a copy of the resource name, the change (`Updated`, `Deleted`, `OwnerTransferred`, `CoAuthorRemoved`), the reason and the UTC time. A playlist, track or album owner transfer writes an `Updated` row and an `OwnerTransferred` row. An album only holds tracks of its owner, so the submitted track list is validated against the new owner and the change fails with a validation error on `TrackIds` while it still includes tracks of the previous owner.

## Track lists

An admin change replaces the whole list in the given order. Duplicates, unknown tracks and tracks that are not active are rejected with a validation error on `TrackIds`. The existing "own tracks only" rule of albums is evaluated against the album owner, not the administrator: a track that belongs to someone else is rejected. Playlists keep their existing rule, which accepts any active track. Read the current list with `GET /admin/playlists/{playlistId}/tracks` or `GET /admin/albums/{albumId}/tracks` before editing: those lists are not paged because the change replaces every track. They return only active tracks, so saving a list built from them also drops links to tracks that are being removed or failed processing.

## Storage usage

The API never walks the bucket. `StorageUsageJob` (Worker) lists the objects under the content roots with `IStorageService.ListObjectsAsync`, sums their sizes and stores one `StorageUsageSnapshot` per run. `GET /admin/storage` returns the latest snapshot and the configured capacity. Snapshots older than `SnapshotRetentionDays` are deleted after each run. See [storage.md](storage.md) for the categories.

Configuration, section `StorageUsage` (API and Worker):

| Key | Default | Meaning |
|---|---|---|
| `CapacityBytes` | 1 TiB | Total capacity shown as 100 percent. Set it to the real size of the volume. |
| `MeasurementIntervalSeconds` | 3600 | Time between measurements (60 to 604800). |
| `SnapshotRetentionDays` | 30 | Snapshots older than this are deleted (1 to 365). |

In Docker use `StorageUsage__CapacityBytes` and so on. The Worker also needs the `Album` section, which `appsettings.json` provides.

## Migrations

`AddUserRole` (additive column, default 0), `AddAdminActivities` and `AddStorageUsageSnapshots` (new tables). `AdminChange.CoAuthorRemoved` is a new enum value stored as an integer, so it needs no migration. Old API and Worker versions ignore the new column and tables, so the rollout order is not critical; apply the migrations before the new Worker starts measuring.
