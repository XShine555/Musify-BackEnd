using MassTransit.Courier.Contracts;
using MassTransit;
using Musify.Infrastructure.MassTransit.Consumers;

namespace Musify.Infrastructure.MassTransit.RoutingSlip
{
    internal static class RoutingSlipBuilderFactory
    {
        internal static RoutingSlipBuilder Create(Guid? correlationId)
        {
            var builder = new RoutingSlipBuilder(NewId.NextGuid());

            if (correlationId != null)
            {
                builder.AddVariable(RoutingSlipVariableNames.Workflow.CorrelationId, correlationId.Value);
            }

            builder.AddSubscription(
                EndpointHelper.BuildConsumerUri(RoutingSlipCleanUpConsumer.QueueName),
                RoutingSlipEvents.Completed | RoutingSlipEvents.Faulted);

            return builder;
        }

        internal static RoutingSlipBuilder CreateProcessing(
            Guid subjectId,
            ProcessingWorkflowKind kind,
            Guid? correlationId)
        {
            var builder = Create(correlationId);
            AddProcessingFailureSubscription(builder, subjectId, kind);

            return builder;
        }

        internal static void AddProcessingFailureSubscription(
            RoutingSlipBuilder builder,
            Guid subjectId,
            ProcessingWorkflowKind kind)
        {
            builder.AddVariable(RoutingSlipVariableNames.Workflow.SubjectId, subjectId);
            builder.AddVariable(RoutingSlipVariableNames.Workflow.ProcessKind, kind.ToString());
            builder.AddSubscription(
                EndpointHelper.BuildConsumerUri(ProcessingSlipFaultConsumer.QueueName),
                RoutingSlipEvents.Faulted);
        }
    }
}
