using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ErrorOr;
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
                var body = await JsonNode.ParseAsync(request.Body, cancellationToken: cancellationToken) as JsonObject;

                if (body == null) return Error.Validation(description: "A playback command object is required.");

                if (!body.ContainsKey("operation")) body = LegacyPlayBackCommandAdapter.Convert(body);

                var command = body.Deserialize<PlayBackCommand>(JsonOptions);

                if (command == null) return Error.Validation(description: "A playback command is required.");

                return command;
            }
            catch (JsonException)
            {
                return Error.Validation(description: "Playback command fields are missing or invalid.");
            }
            catch (InvalidOperationException)
            {
                return Error.Validation(description: "Playback command fields have invalid types.");
            }
            catch (NotSupportedException)
            {
                return Error.Validation(description: "Unknown playback operation.");
            }
        }
    }
}
