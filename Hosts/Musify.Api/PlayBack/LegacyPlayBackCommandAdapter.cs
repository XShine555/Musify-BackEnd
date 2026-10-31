using System.Text.Json;
using System.Text.Json.Nodes;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.PlayBack
{
    // The old wire format is translated only at the HTTP boundary; application models stay operation-specific.
    public static class LegacyPlayBackCommandAdapter
    {
        public static JsonObject Convert(JsonObject legacy)
        {
            var operation = ReadOperation(legacy);

            return new JsonObject
            {
                ["commandId"] = Required(legacy, "commandId"),
                ["expectedVersion"] = Required(legacy, "expectedVersion"),
                ["deviceId"] = Required(legacy, "deviceId"),
                ["operation"] = operation
            };
        }

        static JsonObject ReadOperation(JsonObject legacy)
        {
            var name = Required(legacy, "type").GetValue<string>();

            if (!Enum.TryParse<PlayBackCommandType>(name, ignoreCase: true, out var type)
                || !Enum.IsDefined(type) || type == PlayBackCommandType.None
                || !string.Equals(type.ToString(), name, StringComparison.OrdinalIgnoreCase))
            {
                throw new JsonException("Unknown playback operation.");
            }

            var operation = new JsonObject { ["type"] = type.ToString() };

            switch (type)
            {
                case PlayBackCommandType.Start:
                    operation["context"] = ReadContext(legacy);
                    operation["start"] = ReadStart(legacy);

                    if (HasValue(legacy, "shuffle")) operation["shuffle"] = Required(legacy, "shuffle");

                    break;

                case PlayBackCommandType.Insert:
                    operation["context"] = ReadContext(legacy);
                    operation["placement"] = Required(legacy, "placement");
                    break;

                case PlayBackCommandType.Next:
                case PlayBackCommandType.Ended:
                    operation["expectedEntryId"] = Required(legacy, "expectedEntryId");
                    break;

                case PlayBackCommandType.Select:
                case PlayBackCommandType.Remove:
                case PlayBackCommandType.MoveToEnd:
                    operation["entryId"] = Required(legacy, "entryId");
                    break;

                case PlayBackCommandType.Move:
                    operation["entryId"] = Required(legacy, "entryId");

                    if (HasValue(legacy, "beforeEntryId"))
                    {
                        operation["beforeEntryId"] = Required(legacy, "beforeEntryId");
                    }
                    else
                    {
                        operation["type"] = nameof(PlayBackCommandType.MoveToEnd);
                    }

                    break;

                case PlayBackCommandType.Settings:
                    operation["changes"] = ReadSettings(legacy);
                    break;

                case PlayBackCommandType.Checkpoint:
                    return ReadCheckpoint(legacy);

                case PlayBackCommandType.Seek:
                    operation["expectedEntryId"] = Required(legacy, "expectedEntryId");
                    operation["positionSeconds"] = Required(legacy, "positionSeconds");
                    break;

                case PlayBackCommandType.SetPlaying:
                    operation["expectedEntryId"] = Required(legacy, "expectedEntryId");
                    operation["isPlaying"] = Required(legacy, "isPlaying");
                    break;
            }

            return operation;
        }

        static JsonObject ReadContext(JsonObject legacy)
        {
            var context = Required(legacy, "context") as JsonObject
                ?? throw new JsonException("Playback context must be an object.");
            var name = Required(context, "type").GetValue<string>();

            if (!Enum.TryParse<PlayBackContextType>(name, ignoreCase: true, out var type)
                || !Enum.IsDefined(type) || type == PlayBackContextType.None
                || !string.Equals(type.ToString(), name, StringComparison.OrdinalIgnoreCase))
            {
                throw new JsonException("Unknown playback context.");
            }

            var result = new JsonObject { ["type"] = type.ToString() };

            if (type == PlayBackContextType.Playlist || type == PlayBackContextType.Album
                || type == PlayBackContextType.Mix || type == PlayBackContextType.Track)
            {
                result["id"] = Required(context, "id");
            }
            else if (type == PlayBackContextType.Selection)
            {
                result["trackIds"] = Required(context, "trackIds");
            }
            else if (type == PlayBackContextType.Library && HasValue(context, "sort"))
            {
                result["sort"] = Required(context, "sort");
            }

            return result;
        }

        static JsonObject ReadStart(JsonObject legacy)
        {
            if (HasValue(legacy, "startItemId"))
            {
                return new JsonObject
                {
                    ["type"] = nameof(PlayBackStartType.SourceItem),
                    ["sourceItemId"] = Required(legacy, "startItemId")
                };
            }

            if (HasValue(legacy, "trackId"))
            {
                return new JsonObject
                {
                    ["type"] = nameof(PlayBackStartType.Track),
                    ["trackId"] = Required(legacy, "trackId")
                };
            }

            return new JsonObject { ["type"] = nameof(PlayBackStartType.Beginning) };
        }

        static JsonArray ReadSettings(JsonObject legacy)
        {
            var changes = new JsonArray();

            if (HasValue(legacy, "shuffle"))
            {
                changes.Add(new JsonObject
                {
                    ["type"] = nameof(PlayBackSettingType.Shuffle),
                    ["shuffle"] = Required(legacy, "shuffle")
                });
            }

            if (HasValue(legacy, "repeat"))
            {
                changes.Add(new JsonObject
                {
                    ["type"] = nameof(PlayBackSettingType.Repeat),
                    ["repeat"] = Required(legacy, "repeat")
                });
            }

            return changes;
        }

        static JsonObject ReadCheckpoint(JsonObject legacy)
        {
            var checkpoint = new JsonObject { ["expectedEntryId"] = Required(legacy, "expectedEntryId") };
            var hasPosition = HasValue(legacy, "positionSeconds");
            var hasPlayingState = HasValue(legacy, "isPlaying");

            if (!hasPosition && !hasPlayingState) throw new JsonException("Checkpoint has no values.");

            if (hasPosition) checkpoint["positionSeconds"] = Required(legacy, "positionSeconds");

            if (hasPlayingState) checkpoint["isPlaying"] = Required(legacy, "isPlaying");

            if (hasPosition && hasPlayingState)
            {
                checkpoint["type"] = nameof(PlayBackCommandType.Checkpoint);
            }
            else if (hasPosition)
            {
                checkpoint["type"] = nameof(PlayBackCommandType.Seek);
            }
            else
            {
                checkpoint["type"] = nameof(PlayBackCommandType.SetPlaying);
            }

            return checkpoint;
        }

        static bool HasValue(JsonObject source, string name)
        {
            return source.TryGetPropertyValue(name, out var value) && value != null;
        }

        static JsonNode Required(JsonObject source, string name)
        {
            return source[name]?.DeepClone() ?? throw new JsonException($"Missing {name}.");
        }
    }
}
