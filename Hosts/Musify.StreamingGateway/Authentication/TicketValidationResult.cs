namespace Musify.StreamingGateway.Authentication
{
    public sealed record TicketValidationResult(string Prefix, long? MaxBytes)
    {
        public static readonly TicketValidationResult Invalid = new(string.Empty, null);

        public bool IsValid => Prefix.Length > 0;
    }
}
