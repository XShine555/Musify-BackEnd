using MassTransit;
using MassTransit.Courier.Contracts;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.RoutingSlip;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class ProcessingSlipFaultConsumer(IDatabase database) : IConsumer<RoutingSlipFaulted>
    {
        public const string QueueName = "processing-slip-fault";

        public async Task Consume(ConsumeContext<RoutingSlipFaulted> context)
        {
            var variables = context.Message.Variables;

            if (!variables.TryGetValue(RoutingSlipVariableNames.Workflow.ProcessKind, out var kindObject)
                || !Enum.TryParse<ProcessingWorkflowKind>(kindObject?.ToString(), out var kind)
                || !Enum.IsDefined(kind))
            {
                throw new InvalidOperationException("The routing slip has no valid processing workflow kind.");
            }

            if (!variables.TryGetValue(RoutingSlipVariableNames.Workflow.SubjectId, out var subjectObject)
                || !Guid.TryParse(subjectObject?.ToString(), out var subjectId)
                || subjectId == Guid.Empty)
            {
                throw new InvalidOperationException("The routing slip has no valid processing subject ID.");
            }

            if (kind == ProcessingWorkflowKind.TrackPicture
                || kind == ProcessingWorkflowKind.TrackAudio
                || kind == ProcessingWorkflowKind.TrackSource)
            {
                await MarkUnfinishedTrackProcessingFailedAsync(subjectId, kind, context.CancellationToken);
            }

            switch (kind)
            {
                case ProcessingWorkflowKind.TrackSource:
                case ProcessingWorkflowKind.TrackPicture:
                    await context.Publish(new TrackPictureProcessingFailed(subjectId), context.CancellationToken);
                    break;
                case ProcessingWorkflowKind.TrackAudio:
                    await context.Publish(new TrackAudioProcessingFailed(subjectId), context.CancellationToken);
                    break;
                case ProcessingWorkflowKind.PlayListPicture:
                    await context.Publish(new PlayListPictureProcessingFailed(subjectId), context.CancellationToken);
                    break;
                case ProcessingWorkflowKind.AlbumPicture:
                    await context.Publish(new AlbumPictureProcessingFailed(subjectId), context.CancellationToken);
                    break;
            }

            if (variables.TryGetValue(RoutingSlipVariableNames.Picture.OriginalKey, out var originalKeyObject))
                await PublishOriginalDeletionAsync(context, kind, originalKeyObject?.ToString());
        }

        // The slip undoes its own uploads, but its original was copied by the slip before it. When a creation fails the
        // resource still names that original, so it is kept and the failure workflow of the creation removes it.
        static async Task PublishOriginalDeletionAsync(
            ConsumeContext<RoutingSlipFaulted> context,
            ProcessingWorkflowKind kind,
            string? originalKey)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(originalKey);

            var purpose = kind switch
            {
                ProcessingWorkflowKind.TrackPicture => UploadIntentPurpose.TrackPicture,
                ProcessingWorkflowKind.AlbumPicture => UploadIntentPurpose.AlbumPicture,
                ProcessingWorkflowKind.PlayListPicture => UploadIntentPurpose.PlayListPicture,
                _ => throw new InvalidOperationException($"A {kind} workflow has no picture to delete.")
            };

            await context.Publish(
                new DeletePicturesEvent(
                    purpose,
                    OwnerUserId: null,
                    originalKey,
                    Path.GetFileName(originalKey),
                    SmallName: null,
                    MediumName: null,
                    LargeName: null),
                context.CancellationToken);
        }

        async Task MarkUnfinishedTrackProcessingFailedAsync(
            Guid trackId,
            ProcessingWorkflowKind kind,
            CancellationToken cancellationToken)
        {
            var track = await database.Tracks.SingleOrDefaultAsync(track => track.Id == trackId, cancellationToken);
            if (track == null)
                return;

            if ((kind == ProcessingWorkflowKind.TrackPicture || kind == ProcessingWorkflowKind.TrackSource)
                && track.Pictures.ProcessingStatus != ProcessingStatus.Completed)
            {
                track.Pictures.ProcessingStatus = ProcessingStatus.Failed;
            }

            if ((kind == ProcessingWorkflowKind.TrackAudio || kind == ProcessingWorkflowKind.TrackSource)
                && track.Audio.TranscodeStatus != ProcessingStatus.Completed)
            {
                track.Audio.TranscodeStatus = ProcessingStatus.Failed;
            }

            await database.SaveChangesAsync(cancellationToken);
        }
    }
}
