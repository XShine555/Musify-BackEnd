using System.Security.Cryptography;
using System.Text;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    public static class PlayBackCommandFingerprint
    {
        public static string Create(PlayBackCommand command)
        {
            var formatVersion = GetFormatVersion(command.Operation);
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true);

            WriteToken(writer, $"musify.playBack.command/v{formatVersion}");
            WriteGuid(writer, command.Metadata.CommandId);
            writer.Write(command.Metadata.ExpectedVersion);
            WriteGuid(writer, command.Metadata.DeviceId);
            WriteOperation(writer, command.Operation);
            writer.Flush();

            var hash = SHA256.HashData(buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length)));
            return $"v{formatVersion}:{Convert.ToHexString(hash)}";
        }

        static int GetFormatVersion(PlayBackOperation operation)
        {
            return operation switch
            {
                ClearPlayBackOperation => 3,
                InsertPlayBackOperation insert when insert.Placement == QueuePlacement.End => 3,
                SettingsPlayBackOperation settings when settings.Changes.Count > 1 => 2,
                _ => 1
            };
        }

        static void WriteOperation(BinaryWriter writer, PlayBackOperation operation)
        {
            switch (operation)
            {
                case StartPlayBackOperation start:
                    WriteToken(writer, "start");
                    WriteContext(writer, start.Context);
                    WriteStart(writer, start.Start);
                    writer.Write(start.Shuffle);
                    break;
                case TakeOverPlayBackOperation:
                    WriteToken(writer, "take-over");
                    break;
                case InsertPlayBackOperation insert:
                    WriteToken(writer, "insert");
                    WriteContext(writer, insert.Context);
                    WriteToken(writer, insert.Placement switch
                    {
                        QueuePlacement.Next => "next",
                        QueuePlacement.End => "end",
                        _ => throw new ArgumentOutOfRangeException(nameof(operation), "Unsupported queue placement.")
                    });
                    break;
                case NextPlayBackOperation next:
                    WriteToken(writer, "next");
                    WriteGuid(writer, next.ExpectedEntryId);
                    break;
                case EndedPlayBackOperation ended:
                    WriteToken(writer, "ended");
                    WriteGuid(writer, ended.ExpectedEntryId);
                    break;
                case PreviousPlayBackOperation:
                    WriteToken(writer, "previous");
                    break;
                case SelectPlayBackOperation select:
                    WriteToken(writer, "select");
                    WriteGuid(writer, select.EntryId);
                    break;
                case RemovePlayBackOperation remove:
                    WriteToken(writer, "remove");
                    WriteGuid(writer, remove.EntryId);
                    break;
                case MovePlayBackOperation move:
                    WriteToken(writer, "move");
                    WriteGuid(writer, move.EntryId);
                    WriteGuid(writer, move.BeforeEntryId);
                    break;
                case MoveToEndPlayBackOperation moveToEnd:
                    WriteToken(writer, "move-to-end");
                    WriteGuid(writer, moveToEnd.EntryId);
                    break;
                case ClearPlayBackOperation:
                    WriteToken(writer, "clear");
                    break;
                case SettingsPlayBackOperation settings:
                    WriteToken(writer, "settings");
                    WriteSettings(writer, settings.Changes);
                    break;
                case CheckpointPlayBackOperation checkpoint:
                    WriteToken(writer, "checkpoint");
                    WriteGuid(writer, checkpoint.ExpectedEntryId);
                    WritePosition(writer, checkpoint.PositionSeconds);
                    writer.Write(checkpoint.IsPlaying);
                    break;
                case SeekPlayBackOperation seek:
                    WriteToken(writer, "seek");
                    WriteGuid(writer, seek.ExpectedEntryId);
                    WritePosition(writer, seek.PositionSeconds);
                    break;
                case SetPlayingPlayBackOperation setPlaying:
                    WriteToken(writer, "set-playing");
                    WriteGuid(writer, setPlaying.ExpectedEntryId);
                    writer.Write(setPlaying.IsPlaying);
                    break;
                case TransferPlayBackOperation transfer:
                    WriteToken(writer, "transfer");
                    WriteGuid(writer, transfer.TargetDeviceId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation), "Unsupported PlayBack operation.");
            }
        }

        static void WriteContext(BinaryWriter writer, PlayBackContext context)
        {
            switch (context)
            {
                case PlayListPlayBackContext playList:
                    WriteToken(writer, "playlist");
                    WriteGuid(writer, playList.Id);
                    break;
                case AlbumPlayBackContext album:
                    WriteToken(writer, "album");
                    WriteGuid(writer, album.Id);
                    break;
                case MixPlayBackContext mix:
                    WriteToken(writer, "mix");
                    WriteGuid(writer, mix.Id);
                    break;
                case FavoritesPlayBackContext:
                    WriteToken(writer, "favorites");
                    break;
                case LibraryPlayBackContext library:
                    WriteToken(writer, "library");
                    WriteToken(writer, library.Sort switch
                    {
                        PlayBackLibrarySort.Title => "title",
                        PlayBackLibrarySort.Newest => "newest",
                        _ => throw new ArgumentOutOfRangeException(nameof(context), "Unsupported library sort.")
                    });
                    break;
                case TrackPlayBackContext track:
                    WriteToken(writer, "track");
                    WriteGuid(writer, track.Id);
                    break;
                case SelectionPlayBackContext selection:
                    WriteToken(writer, "selection");
                    writer.Write(selection.TrackIds.Count);
                    foreach (var trackId in selection.TrackIds)
                    {
                        WriteGuid(writer, trackId);
                    }

                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(context), "Unsupported PlayBack context.");
            }
        }

        static void WriteStart(BinaryWriter writer, PlayBackStart start)
        {
            switch (start)
            {
                case BeginningPlayBackStart:
                    WriteToken(writer, "beginning");
                    break;
                case TrackPlayBackStart track:
                    WriteToken(writer, "track");
                    WriteGuid(writer, track.TrackId);
                    break;
                case SourceItemPlayBackStart sourceItem:
                    WriteToken(writer, "source-item");
                    WriteGuid(writer, sourceItem.SourceItemId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(start), "Unsupported PlayBack start selection.");
            }
        }

        static void WriteSettings(BinaryWriter writer, IReadOnlyList<PlayBackSetting> changes)
        {
            writer.Write(changes.Count);
            foreach (var change in changes)
            {
                switch (change)
                {
                    case ShufflePlayBackSetting shuffle:
                        WriteToken(writer, "shuffle");
                        writer.Write(shuffle.Shuffle);
                        break;
                    case RepeatPlayBackSetting repeat:
                        WriteToken(writer, "repeat");
                        WriteToken(writer, repeat.Repeat switch
                        {
                            PlayBackRepeatMode.Off => "off",
                            PlayBackRepeatMode.Track => "track",
                            _ => throw new ArgumentOutOfRangeException(nameof(changes), "Unsupported PlayBack repeat mode.")
                        });
                        break;
                    case AutoplayPlayBackSetting autoplay:
                        WriteToken(writer, "autoplay");
                        writer.Write(autoplay.Autoplay);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(changes), "Unsupported PlayBack setting.");
                }
            }
        }

        static void WriteToken(BinaryWriter writer, string token)
        {
            var bytes = Encoding.UTF8.GetBytes(token);
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

        static void WriteGuid(BinaryWriter writer, Guid value) =>
            writer.Write(value.ToByteArray(bigEndian: true));

        static void WritePosition(BinaryWriter writer, double positionSeconds)
        {
            if (!double.IsFinite(positionSeconds) || positionSeconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(positionSeconds), "A finite nonnegative position is required.");
            }

            if (positionSeconds == 0)
                positionSeconds = 0;

            writer.Write(positionSeconds);
        }
    }
}
