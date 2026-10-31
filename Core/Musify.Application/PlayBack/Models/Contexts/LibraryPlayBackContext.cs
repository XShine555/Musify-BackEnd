using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Contexts
{
    public sealed record LibraryPlayBackContext(LibrarySort Sort = LibrarySort.Title) : PlayBackContext
    {
        [JsonIgnore]
        public override PlayBackContextType Type => PlayBackContextType.Library;
    }
}
