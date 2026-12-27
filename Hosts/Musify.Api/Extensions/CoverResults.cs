using Musify.Application.Contracts;
using Musify.Application.Shared;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace Musify.Api.Extensions
{
    public static class CoverResults
    {
        public static async Task<IResult> StreamAsync(
            IStorageService storageService,
            HttpResponse response,
            CoverLocation location,
            CancellationToken cancellationToken)
        {
            var stream = await storageService.TryGetFileAsync(location.Bucket, location.Key, cancellationToken);
            if (stream == null)
                return Results.NotFound();

            response.Headers.CacheControl = location.IsPublic ? "public, max-age=300" : "private, max-age=300";
            return Results.Stream(stream, location.ContentType);
        }
    }
}
