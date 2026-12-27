using MassTransit;
using MassTransit.Courier.Contracts;
using Microsoft.Extensions.Logging;
using Musify.Infrastructure.Configuration;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class RoutingSlipCleanUpConsumer(
        WorkerConfiguration configuration,
        ILogger<RoutingSlipCleanUpConsumer> logger)
        : IConsumer<RoutingSlipCompleted>, IConsumer<RoutingSlipFaulted>, IConsumer<RoutingSlipCompensationFailed>
    {
        public const string QueueName = "routing-slip-clean-up";

        public Task Consume(ConsumeContext<RoutingSlipCompleted> context)
        {
            return DeleteDirectoryAsync(context.Message.Variables, context.CancellationToken);
        }

        public Task Consume(ConsumeContext<RoutingSlipFaulted> context)
        {
            return DeleteDirectoryAsync(context.Message.Variables, context.CancellationToken);
        }

        public Task Consume(ConsumeContext<RoutingSlipCompensationFailed> context)
        {
            return DeleteDirectoryAsync(context.Message.Variables, context.CancellationToken);
        }

        Task DeleteDirectoryAsync(IDictionary<string, object> variables, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!variables.TryGetValue(RoutingSlipVariableNames.Workflow.TemporaryDirectory, out var value))
            {
                return Task.CompletedTask;
            }

            var path = value?.ToString();
            ArgumentException.ThrowIfNullOrWhiteSpace(path);

            var root = Path.TrimEndingDirectorySeparator(configuration.Routes.TemporaryFilesDirectory);
            var directory = new DirectoryInfo(path);
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

            if (directory.Parent == null
                || !string.Equals(Path.TrimEndingDirectorySeparator(directory.Parent.FullName), root, comparison)
                || !Guid.TryParse(directory.Name, out _))
            {
                throw new InvalidOperationException("The cleanup path must be a workflow directory directly beneath the configured temporary root.");
            }

            try
            {
                if ((File.GetAttributes(directory.FullName) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidOperationException("The cleanup path must not be a symbolic link or junction.");
                }

                directory.Delete(recursive: true);
                logger.LogDebug("Deleted workflow directory {Path}", directory.FullName);
            }
            catch (DirectoryNotFoundException)
            {
                // Completion and compensation can both remove the same working directory.
            }
            catch (FileNotFoundException)
            {
                // A missing workflow directory is already clean.
            }

            return Task.CompletedTask;
        }
    }
}
