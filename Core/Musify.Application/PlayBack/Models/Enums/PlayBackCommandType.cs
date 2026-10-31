using System.Text.Json.Serialization;
using Musify.Application.Serialization;

namespace Musify.Application.PlayBack.Models.Enums
{
    [JsonConverter(typeof(StrictStringEnumConverter<PlayBackCommandType>)) ]
    public enum PlayBackCommandType
    {
        None = 0,
        Start = 1,
        TakeOver = 2,
        Insert = 3,
        Next = 4,
        Ended = 5,
        Previous = 6,
        Select = 7,
        Remove = 8,
        Move = 9,
        Clear = 10,
        Settings = 11,
        Checkpoint = 12,
        Seek = 13,
        SetPlaying = 14,
        MoveToEnd = 15
    }
}
