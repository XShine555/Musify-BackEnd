using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.Shared.Results;

namespace Musify.Api.PlayBack
{
    public union PlayBackCommandReadResult(PlayBackCommand, ValidationFailed) : IAppResult<PlayBackCommand>;

    public static class PlayBackCommandReader
    {
        static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            AllowOutOfOrderMetadataProperties = true,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };

        public static async Task<PlayBackCommandReadResult> ReadAsync(
            HttpRequest request,
            CancellationToken cancellationToken)
        {
            try
            {
                var node = await JsonNode.ParseAsync(request.Body, cancellationToken: cancellationToken);
                var body = node as JsonObject;
                if (body == null)
                    return new ValidationFailed("A playback command object is required.");

                var command = body.Deserialize<PlayBackCommandRequest>(_jsonOptions);
                if (command == null)
                    return new ValidationFailed("A playback command is required.");

                var validated = PlayBackCommandValidator.Validate(command);
                return validated switch
                {
                    PlayBackCommandRequest valid => PlayBackRequestMapper.ToApplication(valid),
                    ValidationFailed error => error,
                };
            }
            catch (JsonException)
            {
                return new ValidationFailed("PlayBack command fields are missing or invalid.");
            }
            catch (InvalidOperationException)
            {
                return new ValidationFailed("PlayBack command fields have invalid types.");
            }
            catch (NotSupportedException)
            {
                return new ValidationFailed("Invalid PlayBack operation.");
            }
        }
    }
}
