using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Operations;
using Musify.Api.DataTransferObjects.PlayBack.Settings;
using Musify.Api.DataTransferObjects.PlayBack.Starts;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.OpenApi
{
    public sealed class PlayBackSchemaTransformer : IOpenApiSchemaTransformer
    {
        public Task TransformAsync(
            OpenApiSchema schema,
            OpenApiSchemaTransformerContext context,
            CancellationToken cancellationToken)
        {
            var baseType = context.JsonTypeInfo.Type.BaseType;

            if (context.JsonTypeInfo.Type == typeof(PlayBackLibrarySort) && schema.Enum != null)
            {
                schema.Enum = schema.Enum
                    .Where(value => value?.ToString() != nameof(PlayBackLibrarySort.None))
                    .ToList();
            }

            if (context.JsonTypeInfo.Type == typeof(PlayBackDeviceType) && schema.Enum != null)
            {
                schema.Enum = schema.Enum
                    .Where(value => value?.ToString() != nameof(PlayBackDeviceType.None))
                    .ToList();
            }

            if (baseType == typeof(PlayBackOperationRequest) || baseType == typeof(PlayBackContextDto)
                || baseType == typeof(PlayBackStartRequest) || baseType == typeof(PlayBackSettingRequest))
            {
                schema.Required ??= new HashSet<string>();
                schema.Required.Add("type");
            }

            return Task.CompletedTask;
        }
    }
}
