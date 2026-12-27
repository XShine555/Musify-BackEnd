namespace Musify.Infrastructure.MassTransit
{
    static class RoutingSlipVariableNames
    {
        internal static class Workflow
        {
            internal const string TemporaryDirectory = "Workflow.TemporalDirectory";
            internal const string CorrelationId = "Workflow.CorrelationId";
            internal const string SubjectId = "Workflow.SubjectId";
            internal const string ProcessKind = "Workflow.ProcessKind";
        }

        internal static class Audio
        {
            internal const string SourceFilePath = "Audio.SourceFilePath";
            internal const string TranscodedDirectory = "Audio.TranscodedDirectory";
            internal const string DurationSeconds = "Audio.DurationSeconds";
            internal const string ProcessedFolderName = "Audio.ProcessedFolderName";
        }

        internal static class Picture
        {
            internal const string OriginalKey = "Picture.OriginalKey";
            internal const string CopiedKey = "Picture.CopiedKey";
            internal const string OriginalFilePath = "Picture.OriginalFilePath";
            internal const string SmallResizedFilePath = "Picture.SmallResizedFilePath";
            internal const string MediumResizedFilePath = "Picture.MediumResizedFilePath";
            internal const string LargeResizedFilePath = "Picture.LargeResizedFilePath";
        }
    }
}
