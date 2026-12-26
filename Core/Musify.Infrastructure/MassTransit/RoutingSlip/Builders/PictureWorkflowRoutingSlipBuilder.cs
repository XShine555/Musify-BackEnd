using MassTransit;
using Musify.Application.Events;
using Musify.Application.Shared;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Activities.Pictures;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.RoutingSlip.Builders
{
    public class PictureWorkflowRoutingSlipBuilder(WorkerConfiguration workerConfiguration)
    {
        public RoutingSlipBuilder Build(ChangeTrackPictureEvent message, Guid? correlationId)
        {
            var routingSlipBuilder = BuildPictureWorkflow(
                message.Bucket,
                message.SourceKey,
                message.Small,
                message.Medium,
                message.Large,
                correlationId);

            routingSlipBuilder.AddActivity(
                ActivityNames.ChangeTrackPicture,
                EndpointHelper.BuildExecuteActivityUri(ChangeTrackPictureActivity.ExecuteEndpointName),
                new ChangeTrackPictureArguments(
                    message.TrackId,
                    message.SourceKey,
                    RoutingSlipVariableNames.Picture.SmallResizedFilePath,
                    RoutingSlipVariableNames.Picture.MediumResizedFilePath,
                    RoutingSlipVariableNames.Picture.LargeResizedFilePath));

            RoutingSlipBuilderFactory.AddProcessingFailureSubscription(
                routingSlipBuilder,
                message.TrackId,
                ProcessingWorkflowKind.TrackPicture);

            return routingSlipBuilder;
        }

        public RoutingSlipBuilder Build(ChangePlayListPictureEvent message, Guid? correlationId)
        {
            var routingSlipBuilder = BuildPictureWorkflow(
                message.Bucket,
                message.SourceKey,
                message.Small,
                message.Medium,
                message.Large,
                correlationId);

            routingSlipBuilder.AddActivity(
                ActivityNames.ChangePlayListPicture,
                EndpointHelper.BuildExecuteActivityUri(ChangePlayListPictureActivity.ExecuteEndpointName),
                new ChangePlayListPictureArguments(
                    message.PlayListId,
                    message.SourceKey,
                    RoutingSlipVariableNames.Picture.SmallResizedFilePath,
                    RoutingSlipVariableNames.Picture.MediumResizedFilePath,
                    RoutingSlipVariableNames.Picture.LargeResizedFilePath));

            RoutingSlipBuilderFactory.AddProcessingFailureSubscription(
                routingSlipBuilder,
                message.PlayListId,
                ProcessingWorkflowKind.PlayListPicture);

            return routingSlipBuilder;
        }

        public RoutingSlipBuilder Build(ChangeAlbumPictureEvent message, Guid? correlationId)
        {
            var routingSlipBuilder = BuildPictureWorkflow(
                message.Bucket,
                message.SourceKey,
                message.Small,
                message.Medium,
                message.Large,
                correlationId);

            routingSlipBuilder.AddActivity(
                ActivityNames.ChangeAlbumPicture,
                EndpointHelper.BuildExecuteActivityUri(ChangeAlbumPictureActivity.ExecuteEndpointName),
                new ChangeAlbumPictureArguments(
                    message.AlbumId,
                    message.SourceKey,
                    RoutingSlipVariableNames.Picture.SmallResizedFilePath,
                    RoutingSlipVariableNames.Picture.MediumResizedFilePath,
                    RoutingSlipVariableNames.Picture.LargeResizedFilePath));

            RoutingSlipBuilderFactory.AddProcessingFailureSubscription(
                routingSlipBuilder,
                message.AlbumId,
                ProcessingWorkflowKind.AlbumPicture);

            return routingSlipBuilder;
        }

        RoutingSlipBuilder BuildPictureWorkflow(
            string bucket,
            string sourceKey,
            ImageSize small,
            ImageSize medium,
            ImageSize large,
            Guid? correlationId)
        {
            var routingSlipBuilder = RoutingSlipBuilderFactory.Create(correlationId);
            routingSlipBuilder.AddVariable(RoutingSlipVariableNames.Picture.OriginalKey, sourceKey);

            routingSlipBuilder.AddActivity(
                ActivityNames.GeneratePictureWorkflowPaths,
                EndpointHelper.BuildExecuteActivityUri(GeneratePictureWorkflowPathsActivity.ExecuteEndpointName),
                new GeneratePictureWorkflowPathsArguments(
                    workerConfiguration.Routes.TemporaryFilesDirectory,
                    sourceKey));

            routingSlipBuilder.AddActivity(
                ActivityNames.DownloadFile,
                EndpointHelper.BuildExecuteActivityUri(DownloadFileFromBucketActivity.ExecuteEndpointName),
                new DownloadFileFromBucketArguments(
                    bucket,
                    sourceKey,
                    RoutingSlipVariableNames.Picture.OriginalFilePath));

            AddResizeActivity(
                routingSlipBuilder,
                ActivityNames.ResizeSmall,
                ActivityNames.UploadSmall,
                bucket,
                RoutingSlipVariableNames.Picture.SmallResizedFilePath,
                small);

            AddResizeActivity(
                routingSlipBuilder,
                ActivityNames.ResizeMedium,
                ActivityNames.UploadMedium,
                bucket,
                RoutingSlipVariableNames.Picture.MediumResizedFilePath,
                medium);

            AddResizeActivity(
                routingSlipBuilder,
                ActivityNames.ResizeLarge,
                ActivityNames.UploadLarge,
                bucket,
                RoutingSlipVariableNames.Picture.LargeResizedFilePath,
                large);

            return routingSlipBuilder;
        }

        static void AddResizeActivity(
            RoutingSlipBuilder routingSlipBuilder,
            string resizeActivityName,
            string uploadActivityName,
            string bucketName,
            string destinationFilePathVariableName,
            ImageSize imageSize)
        {
            routingSlipBuilder.AddActivity(
                resizeActivityName,
                EndpointHelper.BuildExecuteActivityUri(ResizePictureActivity.ExecuteEndpointName),
                new ResizePictureLocalArguments(
                    RoutingSlipVariableNames.Picture.OriginalFilePath,
                    destinationFilePathVariableName,
                    imageSize.Width,
                    imageSize.Height));

            routingSlipBuilder.AddActivity(
                uploadActivityName,
                EndpointHelper.BuildExecuteActivityUri(UploadFileToBucketActivity.ExecuteEndpointName),
                new UploadFileToBucketArguments(
                    destinationFilePathVariableName,
                    bucketName,
                    imageSize.SavePath));
        }
    }
}
