using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Models.Starts;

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

            if (baseType == typeof(PlayBackOperation) || baseType == typeof(PlayBackContext)
                || baseType == typeof(PlayBackStart) || baseType == typeof(PlayBackSetting))
            {
                schema.Required ??= new HashSet<string>();
                schema.Required.Add("type");
            }

            return Task.CompletedTask;
        }
    }
}
