using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ErrorOr;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Application.PlayBack.Models;

namespace Musify.Api.PlayBack
{
    public static class PlayBackCommandReader
    {
        static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            AllowOutOfOrderMetadataProperties = true,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };

        public static async Task<ErrorOr<PlayBackCommand>> ReadAsync(
            HttpRequest request,
            CancellationToken cancellationToken)
        {
            try
            {
                var node = await JsonNode.ParseAsync(request.Body, cancellationToken: cancellationToken);
                var body = node as JsonObject;
                if (body == null)
                    return Error.Validation(description: "A playback command object is required.");

                var command = body.Deserialize<PlayBackCommandRequest>(_jsonOptions);
                if (command == null)
                    return Error.Validation(description: "A playback command is required.");

                var validated = PlayBackCommandValidator.Validate(command);
                if (validated.IsError)
                    return validated.Errors;

                return PlayBackRequestMapper.ToApplication(validated.Value);
            }
            catch (JsonException)
            {
                return Error.Validation(description: "PlayBack command fields are missing or invalid.");
            }
            catch (InvalidOperationException)
            {
                return Error.Validation(description: "PlayBack command fields have invalid types.");
            }
            catch (NotSupportedException)
            {
                return Error.Validation(description: "Invalid PlayBack operation.");
            }
        }
    }
}
