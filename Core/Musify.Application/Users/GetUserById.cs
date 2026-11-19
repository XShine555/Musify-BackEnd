using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Users.Responses;

namespace Musify.Application.Users
{
    public union GetUserByIdResult(UserApplicationResponse, NotFound) : IAppResult<UserApplicationResponse>;

    public record GetUserByIdQuery(long Id)
        : IQuery<GetUserByIdResult>;

    public class GetUserByIdQueryHandler(IDatabase database)
        : IQueryHandler<GetUserByIdQuery, GetUserByIdResult>
    {
        public async ValueTask<GetUserByIdResult> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
        {
            var user = await database.Users
                .AsNoTracking()
                .Where(u => u.Id == request.Id)
                .Select(u => UserApplicationResponse.FromEntity(u))
                .SingleOrDefaultAsync(cancellationToken);

            if (user == null)
                return new NotFound($"User {request.Id} not found");

            return user;
        }
    }
}
