using MassTransit;
using MassTransit.Courier.Contracts;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.RoutingSlip;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class ProcessingSlipFaultConsumer(IDatabase database)
        : IConsumer<RoutingSlipFaulted>, IConsumer<RoutingSlipCompensationFailed>
    {
        public const string QueueName = "processing-slip-fault";

        public async Task Consume(ConsumeContext<RoutingSlipFaulted> context)
        {
            var variables = context.Message.Variables;
            var kind = await ReportFailureAsync(context, variables);

            // Only when the copy itself failed. Later failures undo it, and they also give the upload back to the user,
            // who can use it again with the same key.
            var didCopyFail = context.Message.ActivityExceptions
                .Any(exception => exception.Name == ActivityNames.CopyPictureToFinal);
            if (didCopyFail && variables.TryGetValue(RoutingSlipVariableNames.Picture.CopiedKey, out var copiedKey))
                await PublishPictureDeletionAsync(context, kind, copiedKey?.ToString(), variables);
        }

        public async Task Consume(ConsumeContext<RoutingSlipCompensationFailed> context) =>
            await ReportFailureAsync(context, context.Message.Variables);

        async Task<ProcessingWorkflowKind> ReportFailureAsync(ConsumeContext context, IDictionary<string, object> variables)
        {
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

            if (variables.TryGetValue(RoutingSlipVariableNames.Picture.OriginalKey, out var originalKey))
                await PublishPictureDeletionAsync(context, kind, originalKey?.ToString(), variables);

            if (variables.TryGetValue(RoutingSlipVariableNames.Audio.ProcessedFolderName, out var folderName))
                await PublishAudioDeletionAsync(context, folderName?.ToString());

            return kind;
        }

        // A slip undoes the uploads it finished, but not the one that failed, whose file may be in the storage: the
        // worker can stop between writing it and recording it. The names are known before the files are written. Its
        // original was copied by the slip before it. When a creation fails the resource still names that original, so
        // it is kept and the failure workflow of the creation removes it.
        static async Task PublishPictureDeletionAsync(
            ConsumeContext context,
            ProcessingWorkflowKind kind,
            string? originalKey,
            IDictionary<string, object> variables)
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
                    ReadFileName(variables, RoutingSlipVariableNames.Picture.SmallResizedFilePath),
                    ReadFileName(variables, RoutingSlipVariableNames.Picture.MediumResizedFilePath),
                    ReadFileName(variables, RoutingSlipVariableNames.Picture.LargeResizedFilePath)),
                context.CancellationToken);
        }

        static string? ReadFileName(IDictionary<string, object> variables, string variable) =>
            variables.TryGetValue(variable, out var path) ? Path.GetFileName(path?.ToString()) : null;

        static async Task PublishAudioDeletionAsync(ConsumeContext context, string? folderName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(folderName);

            await context.Publish(new DeleteTrackAudioEvent(folderName), context.CancellationToken);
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
