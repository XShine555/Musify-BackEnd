using Mediator;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.Administration;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.Extensions;
using Musify.Api.Mappers;
using Musify.Application.Administration;
using Musify.Application.Administration.Responses;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;

namespace Musify.Api.Endpoints
{
    public static class AdminEndpoints
    {
        public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/admin")
                .WithTags("Administration")
                .RequireAuthorization(AuthorizationPolicies.Administrator);

            group.MapGet("/overview", GetAdminOverview)
                .WithName("GetAdminOverview")
                .WithSummary("Get Content Totals And The Most Recent Administration Activity.")
                .Produces<AdminOverviewResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("/users", GetAdminUsers)
                .WithName("GetAdminUsers")
                .WithSummary("Get Paginated Users With Their Roles.")
                .Produces<PageResponse<AdminUserResponse>>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("/activity", GetAdminActivity)
                .WithName("GetAdminActivity")
                .WithSummary("Get The Paginated Administration Activity Log.")
                .Produces<PageResponse<AdminActivityResponse>>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("/storage", GetStorageUsage)
                .WithName("GetStorageUsage")
                .WithSummary("Get The Latest Storage Usage Measurement.")
                .Produces<StorageUsageResponse>()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapAdminTrackEndpoints();
            group.MapAdminPlayListEndpoints();
            group.MapAdminAlbumEndpoints();

            return app;
        }

        static async Task<IResult> GetAdminOverview(
            IMediator mediator,
            CancellationToken cancellationToken,
            int recentActivityCount = 10)
        {
            var result = await mediator.Send(new GetAdminOverviewQuery(recentActivityCount), cancellationToken);
            return result switch
            {
                AdminOverviewApplicationResponse value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetAdminUsers(
            IMediator mediator,
            string? search,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetAdminUsersQuery(search, pageNumber, pageSize), cancellationToken);
            return result switch
            {
                PaginatedResponse<AdminUserApplicationResponse> value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetAdminActivity(
            IMediator mediator,
            string? search,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetAdminActivityQuery(search, pageNumber, pageSize), cancellationToken);
            return result switch
            {
                PaginatedResponse<AdminActivityApplicationResponse> value =>
                    Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetStorageUsage(
            IMediator mediator,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetStorageUsageQuery(), cancellationToken);
            return result switch
            {
                StorageUsageApplicationResponse value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }
    }
}
