using System.Text.Json.Serialization;

namespace Musify.Application.Serialization
{
    public sealed class StrictStringEnumConverter<TEnum>()
        : JsonStringEnumConverter<TEnum>(namingPolicy: null, allowIntegerValues: false)
        where TEnum : struct, Enum
    {
    }
}
