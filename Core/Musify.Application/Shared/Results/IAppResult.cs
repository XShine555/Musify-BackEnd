namespace Musify.Application.Shared.Results
{
    // Implemented by every use case union. TValue is the success payload type;
    // Value exposes the boxed case so the HTTP boundary can map any union generically.
    public interface IAppResult
    {
        object? Value { get; }
    }

    public interface IAppResult<TValue> : IAppResult
    {
    }
}
