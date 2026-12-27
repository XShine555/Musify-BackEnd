namespace Musify.Application.Events
{
    /// <summary>Requests the deletion of a folder of processed audio that no track ended up using.</summary>
    public record DeleteTrackAudioEvent(string FolderName);
}
