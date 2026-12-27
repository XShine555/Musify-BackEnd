namespace Musify.Domain.ValueObjects
{
    // No Unknown member: the client contract lists every member, and 0 is left free to notice a missing value.
    public enum MixKind
    {
        Discovery = 1,
        Daily = 2
    }
}
