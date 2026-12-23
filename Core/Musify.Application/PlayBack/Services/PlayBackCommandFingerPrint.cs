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
    public static class PlayBackCommandFingerPrint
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
            if (operation.Type == PlayBackCommandType.Clear)
                return 3;

            if (operation.Type == PlayBackCommandType.Insert
                && ((InsertPlayBackOperation)operation).Placement == QueuePlacement.End)
                return 3;

            if (operation.Type != PlayBackCommandType.Settings)
                return 1;

            var settings = (SettingsPlayBackOperation)operation;
            if (settings.Changes.Count > 1)
                return 2;

            return 1;
        }

        static void WriteOperation(BinaryWriter writer, PlayBackOperation operation)
        {
            switch (operation.Type)
            {
                case PlayBackCommandType.Start:
                    {
                        var start = (StartPlayBackOperation)operation;
                        WriteToken(writer, "start");
                        WriteContext(writer, start.Context);
                        WriteStart(writer, start.Start);
                        writer.Write(start.Shuffle);
                        break;
                    }
                case PlayBackCommandType.TakeOver:
                    WriteToken(writer, "take-over");
                    break;
                case PlayBackCommandType.Insert:
                    {
                        var insert = (InsertPlayBackOperation)operation;
                        WriteToken(writer, "insert");
                        WriteContext(writer, insert.Context);
                        WriteToken(writer, insert.Placement switch
                        {
                            QueuePlacement.Next => "next",
                            QueuePlacement.End => "end",
                            _ => throw new ArgumentOutOfRangeException(nameof(operation), "Unsupported queue placement.")
                        });
                        break;
                    }
                case PlayBackCommandType.Next:
                    WriteToken(writer, "next");
                    WriteGuid(writer, ((NextPlayBackOperation)operation).ExpectedEntryId);
                    break;
                case PlayBackCommandType.Ended:
                    WriteToken(writer, "ended");
                    WriteGuid(writer, ((EndedPlayBackOperation)operation).ExpectedEntryId);
                    break;
                case PlayBackCommandType.Previous:
                    WriteToken(writer, "previous");
                    break;
                case PlayBackCommandType.Select:
                    WriteToken(writer, "select");
                    WriteGuid(writer, ((SelectPlayBackOperation)operation).EntryId);
                    break;
                case PlayBackCommandType.Remove:
                    WriteToken(writer, "remove");
                    WriteGuid(writer, ((RemovePlayBackOperation)operation).EntryId);
                    break;
                case PlayBackCommandType.Move:
                    {
                        var move = (MovePlayBackOperation)operation;
                        WriteToken(writer, "move");
                        WriteGuid(writer, move.EntryId);
                        WriteGuid(writer, move.BeforeEntryId);
                        break;
                    }
                case PlayBackCommandType.MoveToEnd:
                    WriteToken(writer, "move-to-end");
                    WriteGuid(writer, ((MoveToEndPlayBackOperation)operation).EntryId);
                    break;
                case PlayBackCommandType.Clear:
                    WriteToken(writer, "clear");
                    break;
                case PlayBackCommandType.Settings:
                    WriteToken(writer, "settings");
                    WriteSettings(writer, ((SettingsPlayBackOperation)operation).Changes);
                    break;
                case PlayBackCommandType.Checkpoint:
                    {
                        var checkpoint = (CheckpointPlayBackOperation)operation;
                        WriteToken(writer, "checkpoint");
                        WriteGuid(writer, checkpoint.ExpectedEntryId);
                        WritePosition(writer, checkpoint.PositionSeconds);
                        writer.Write(checkpoint.IsPlaying);
                        break;
                    }
                case PlayBackCommandType.Seek:
                    {
                        var seek = (SeekPlayBackOperation)operation;
                        WriteToken(writer, "seek");
                        WriteGuid(writer, seek.ExpectedEntryId);
                        WritePosition(writer, seek.PositionSeconds);
                        break;
                    }
                case PlayBackCommandType.SetPlaying:
                    {
                        var playing = (SetPlayingPlayBackOperation)operation;
                        WriteToken(writer, "set-playing");
                        WriteGuid(writer, playing.ExpectedEntryId);
                        writer.Write(playing.IsPlaying);
                        break;
                    }
                case PlayBackCommandType.Transfer:
                    WriteToken(writer, "transfer");
                    WriteGuid(writer, ((TransferPlayBackOperation)operation).TargetDeviceId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation), "UnSupported PlayBack operation.");
            }
        }

        static void WriteContext(BinaryWriter writer, PlayBackContext context)
        {
            switch (context.Type)
            {
                case PlayBackContextKind.Playlist:
                    WriteToken(writer, "playlist");
                    WriteGuid(writer, ((PlaylistPlayBackContext)context).Id);
                    return;
                case PlayBackContextKind.Album:
                    WriteToken(writer, "album");
                    WriteGuid(writer, ((AlbumPlayBackContext)context).Id);
                    return;
                case PlayBackContextKind.Mix:
                    WriteToken(writer, "mix");
                    WriteGuid(writer, ((MixPlayBackContext)context).Id);
                    return;
                case PlayBackContextKind.Favorites:
                    WriteToken(writer, "favorites");
                    return;
                case PlayBackContextKind.Library:
                    WriteToken(writer, "library");
                    WriteToken(writer, ((LibraryPlayBackContext)context).Sort switch
                    {
                        PlayBackLibrarySort.Title => "title",
                        PlayBackLibrarySort.Newest => "newest",
                        _ => throw new ArgumentOutOfRangeException(nameof(context), "UnSupported library sort.")
                    });
                    return;
                case PlayBackContextKind.Track:
                    WriteToken(writer, "track");
                    WriteGuid(writer, ((TrackPlayBackContext)context).Id);
                    return;
                case PlayBackContextKind.Selection:
                    {
                        var trackIds = ((SelectionPlayBackContext)context).TrackIds;
                        WriteToken(writer, "selection");
                        writer.Write(trackIds.Count);
                        foreach (var trackId in trackIds)
                        {
                            WriteGuid(writer, trackId);
                        }

                        return;
                    }
            }

            throw new ArgumentOutOfRangeException(nameof(context), "UnSupported PlayBack context.");
        }

        static void WriteStart(BinaryWriter writer, PlayBackStart start)
        {
            switch (start.Type)
            {
                case PlayBackStartType.Beginning:
                    WriteToken(writer, "beginning");
                    return;
                case PlayBackStartType.Track:
                    WriteToken(writer, "track");
                    WriteGuid(writer, ((TrackPlayBackStart)start).TrackId);
                    return;
                case PlayBackStartType.SourceItem:
                    WriteToken(writer, "source-item");
                    WriteGuid(writer, ((SourceItemPlayBackStart)start).SourceItemId);
                    return;
            }

            throw new ArgumentOutOfRangeException(nameof(start), "UnSupported PlayBack start selection.");
        }

        static void WriteSettings(BinaryWriter writer, IReadOnlyList<PlayBackSetting> changes)
        {
            writer.Write(changes.Count);
            foreach (var change in changes)
            {
                switch (change.Type)
                {
                    case PlayBackSettingType.Shuffle:
                        WriteToken(writer, "shuffle");
                        writer.Write(((ShufflePlayBackSetting)change).Shuffle);
                        break;
                    case PlayBackSettingType.Repeat:
                        WriteToken(writer, "repeat");
                        WriteToken(writer, ((RepeatPlayBackSetting)change).Repeat switch
                        {
                            PlayBackRepeatMode.Off => "off",
                            PlayBackRepeatMode.Track => "track",
                            _ => throw new ArgumentOutOfRangeException(nameof(changes), "UnSupported PlayBack repeat mode.")
                        });
                        break;
                    case PlayBackSettingType.Autoplay:
                        WriteToken(writer, "autoplay");
                        writer.Write(((AutoplayPlayBackSetting)change).Autoplay);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(changes), "UnSupported PlayBack setting.");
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
