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
        static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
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
                if (await JsonNode.ParseAsync(request.Body, cancellationToken: cancellationToken) is not JsonObject body)
                    return Error.Validation(description: "A playback command object is required.");

                if (body.Deserialize<PlayBackCommandRequest>(JsonOptions) is not PlayBackCommandRequest command)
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
