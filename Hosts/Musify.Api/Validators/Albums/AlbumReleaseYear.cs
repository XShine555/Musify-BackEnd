namespace Musify.Api.Validators.Albums
{
    public static class AlbumReleaseYear
    {
        public const int Earliest = 1877;

        public static int GetLatest(TimeProvider timeProvider) => timeProvider.GetUtcNow().Year + 1;
    }
}
