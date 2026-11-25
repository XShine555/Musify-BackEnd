# Notifications

Notifications tell a user that something happened to a resource they care about. The first producers are the co-author invitation flow (see [co-authors.md](co-authors.md)). The web client polls the unread count; push delivery over SignalR is not implemented.

## Model

`Notification` (`Domain/Entities/Notifications`):

| Field | Meaning |
|---|---|
| `RecipientUserId` | The only user who can read or change the notification. |
| `Type` | `NotificationType`: `CoAuthorInvitationReceived`, `CoAuthorInvitationAccepted`, `CoAuthorInvitationRejected`, `CoAuthorRemoved`, `CoAuthorLeft` (`Unknown = 0` is never stored). |
| `ActorUserId` | The user whose action caused it. For an administrator removal it is the administrator. |
| `ResourceKind`, `ResourceId` | `Track` or `PlayList` and its id. There is no foreign key, so the notification outlives the resource. |
| `ResourceName` | Copy of the title or name when the notification was created. |
| `CreatedAt`, `ReadAt` | UTC. `ReadAt` is `null` while unread. |

Both users have a `Restrict` foreign key. The index `(RecipientUserId, CreatedAt)` serves the list and the unread count.

## Publishing

`NotificationPublisher` (`Application/Notifications/Services`) only adds the row to the `IDatabase` change tracker. The handler that causes the notification saves it in its own `SaveChangesAsync`, so a change and its notification are atomic. `WithdrawInvitationAsync` removes the pending invitation notification of a user when an invitation is cancelled, so the recipient never sees an invitation that no longer exists.

## Routes

All routes require authentication and only ever touch the notifications of the caller.

| Route | Purpose |
|---|---|
| `GET /notifications?unreadOnly=false&pageNumber=1&pageSize=10` | Page of notifications, newest first (page size capped at 100). |
| `GET /notifications/unread-count` | `{ "count": n }`. |
| `POST /notifications/{notificationId}/read` | Mark one as read (204). Reading twice keeps the first timestamp. A notification of another user answers 404, the same as a missing one. |
| `POST /notifications/read-all` | Mark every unread notification of the caller as read (204). |

Responses carry `actorUserId` as a decimal string and `actorName`. Enums serialize as strings.

## Migration

`AddNotifications` creates the `Notifications` table and its index. It is additive, so old API and Worker versions ignore it.
