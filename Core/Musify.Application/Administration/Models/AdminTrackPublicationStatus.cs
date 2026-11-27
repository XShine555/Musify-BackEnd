namespace Musify.Application.Administration.Models
{
    /// <summary>
    /// Whether a track can be played by listeners: its audio is transcoded and it is not being removed.
    /// </summary>
    public enum AdminTrackPublicationStatus
    {
        Published = 0,
        Draft = 1
    }
}
