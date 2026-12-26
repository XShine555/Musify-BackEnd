using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Tracks
{
    public union GetTracksResult(TracksSearchResponse, ValidationFailed);

    public record GetTracksQuery(string? Name, int PageNumber, int PageSize, long? RequestingUserId, Genre? Genre = null)
        : IQuery<GetTracksResult>;

    public class GetTracksQueryHandler(IDatabase database)
        : IQueryHandler<GetTracksQuery, GetTracksResult>
    {
        const int MaximumSearchTerms = 10;

        public async ValueTask<GetTracksResult> Handle(GetTracksQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var tracksQuery = database.Tracks
                .AsNoTracking()
                .Include(track => track.Owner)
                .Include(track => track.Tags)
                .IncludeAcceptedCoAuthors()
                .IncludeAlbums()
                .Where(track => track.LifeCycleStatus == LifeCycleStatus.Active)
                .Where(track => track.UserTracks.Any());

            var normalizedName = request.Name?.Trim().ToUpperInvariant() ?? string.Empty;

            // Every word has to be found somewhere, so "queen rock" narrows to the rock songs by Queen.
            foreach (var term in GetSearchTerms(normalizedName))
            {
                var genres = GenreSearch.Match(term);
                tracksQuery = tracksQuery.Where(track =>
                    track.NormalizedTitle.Contains(term)
                    || track.Owner.NormalizedName.Contains(term)
                    || track.CoAuthors.Any(coAuthor =>
                        coAuthor.Status == CoAuthorStatus.Accepted && coAuthor.User.NormalizedName.Contains(term))
                    || track.Tags.Any(tag => genres.Contains(tag.Tag)));
            }

            if (request.Genre != null)
            {
                var genre = request.Genre.Value;
                tracksQuery = tracksQuery.Where(track => track.Tags.Any(tag => tag.Tag == genre));
            }

            var totalCount = await tracksQuery.CountAsync(cancellationToken);

            var orderedTracks = normalizedName == string.Empty
                ? tracksQuery.OrderByDescending(track => track.CreatedAt)
                : OrderByRelevance(tracksQuery, normalizedName);

            var pagedEntities = await orderedTracks
                .ThenBy(track => track.Id)
                .Select(track => new { Track = track, ListensCount = track.ListeningHistories.Count(l => l.IsCounted) })
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var items = pagedEntities
                .Select(x => TrackSearchItemResponse.FromTrack(TrackApplicationResponse.FromEntity(x.Track, x.ListensCount, request.RequestingUserId)))
                .ToList();

            return new TracksSearchResponse(
                items,
                pagedEntities.PageNumber,
                pagedEntities.PageSize,
                pagedEntities.PageCount,
                pagedEntities.TotalItemCount,
                pagedEntities.HasPreviousPage,
                pagedEntities.HasNextPage);
        }

        // The closest title comes first, and the most played song decides between equally close ones.
        static IOrderedQueryable<Track> OrderByRelevance(IQueryable<Track> tracks, string normalizedName) =>
            tracks
                .OrderByDescending(track => track.NormalizedTitle == normalizedName)
                .ThenByDescending(track => track.NormalizedTitle.StartsWith(normalizedName))
                .ThenByDescending(track => track.NormalizedTitle.Contains(normalizedName))
                .ThenByDescending(track => track.ListeningHistories.Count(listen => listen.IsCounted))
                .ThenByDescending(track => track.CreatedAt);

        static IEnumerable<string> GetSearchTerms(string search)
        {
            var terms = search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            // A lone "-" or "&" between words is punctuation, not something to look for.
            var words = terms.Where(term => term.Any(char.IsLetterOrDigit)).ToArray();

            return (words.Length > 0 ? words : terms).Distinct().Take(MaximumSearchTerms);
        }
    }
}
