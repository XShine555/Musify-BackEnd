namespace Musify.Domain.ValueObjects
{
    public enum NotificationType
    {
        Unknown = 0,
        CoAuthorInvitationReceived = 1,
        CoAuthorInvitationAccepted = 2,
        CoAuthorInvitationRejected = 3,
        CoAuthorRemoved = 4,
        CoAuthorLeft = 5
    }
}
