# Backend documentation

Musify's backend: upload tracks, process them (transcode audio to `.m4a`, generate thumbnails), organize them into playlists, and stream them without the bytes passing through the API.

Repository rules are in [AGENTS.md](../AGENTS.md). Deployment belongs to the Deploy repository.

## Index

- [architecture.md](architecture.md): principles, components and the main flows.
- [projects.md](projects.md): what each project is for.
- [development.md](development.md): running and testing locally.
- [authentication.md](authentication.md): Zitadel, JWT validation, roles and user sync.
- [administration.md](administration.md): the `/admin` routes, the activity log and storage usage.
- [co-authors.md](co-authors.md): co-authors of tracks and playlists, invitations and permissions.
- [notifications.md](notifications.md): the notification model, publisher and routes.
- [storage.md](storage.md): SeaweedFS, key layout, presigned URLs.
- [streaming.md](streaming.md): stream tickets and the gateway.
- [media-processing.md](media-processing.md): the worker and its MassTransit workflows.
- [playback-queue.md](playback-queue.md): the server playback queue, devices and commands.
- [playback-fingerprints.md](playback-fingerprints.md): the command fingerprint format.

Shared infrastructure (PostgreSQL, Zitadel, SeaweedFS, RabbitMQ, Jaeger) is not run by this repository: it comes from VPS Services.
