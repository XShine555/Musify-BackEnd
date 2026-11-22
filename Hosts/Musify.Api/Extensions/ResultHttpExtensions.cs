using Musify.Application.Shared.Results;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace Musify.Api.Extensions
{
    public static class ResultHttpExtensions
    {
        public static IResult ToHttpResult(this IAppError error)
        {
            return error switch
            {
                ValidationFailed validation => Results.ValidationProblem(ToValidationDictionary(validation.Issues)),
                NotFound notFound => Results.NotFound(notFound.Description),
                Unauthorized => Results.Unauthorized(),
                Forbidden => Results.StatusCode(StatusCodes.Status403Forbidden),
                Conflict conflict => Results.Conflict(conflict.Description),
                _ => Results.Problem(error.Description),
            };
        }

        static Dictionary<string, string[]> ToValidationDictionary(IReadOnlyList<ValidationIssue> issues) =>
            issues.GroupBy(issue => issue.Key)
                .ToDictionary(group => group.Key, group => group.Select(issue => issue.Description).ToArray());
    }
}
