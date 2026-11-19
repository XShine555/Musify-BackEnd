using Musify.Application.Shared.Results;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace Musify.Api.Extensions
{
    public static class ResultHttpExtensions
    {
        public static IResult ToHttpResult<TValue>(this IAppResult<TValue> result)
        {
            return result.Value switch
            {
                Success => Results.NoContent(),
                IAppError error => Problem(error),
                _ => Results.Ok(result.Value),
            };
        }

        public static IResult ToHttpResult<TValue, TResponse>(this IAppResult<TValue> result, Func<TValue, TResponse> map)
        {
            if (result.Value is IAppError error)
                return Problem(error);

            return Results.Ok(map((TValue)result.Value!));
        }

        public static IResult ToCreatedResult<TValue>(this IAppResult<TValue> result, Func<TValue, string> locationFactory)
        {
            if (result.Value is IAppError error)
                return Problem(error);

            var value = (TValue)result.Value!;
            return Results.Created(locationFactory(value), value);
        }

        public static IResult ToCreatedResult<TValue, TResponse>(
            this IAppResult<TValue> result,
            Func<TValue, TResponse> map,
            Func<TResponse, string> locationFactory)
        {
            if (result.Value is IAppError error)
                return Problem(error);

            var response = map((TValue)result.Value!);
            return Results.Created(locationFactory(response), response);
        }

        public static IResult ToHttpResult(this IAppError error) => Problem(error);

        static IResult Problem(IAppError error) => error switch
        {
            ValidationFailed validation => Results.ValidationProblem(ToValidationDictionary(validation.Issues)),
            NotFound notFound => Results.NotFound(notFound.Description),
            Unauthorized => Results.Unauthorized(),
            Forbidden => Results.StatusCode(StatusCodes.Status403Forbidden),
            Conflict conflict => Results.Conflict(conflict.Description),
            _ => Results.Problem(error.Description),
        };

        static Dictionary<string, string[]> ToValidationDictionary(IReadOnlyList<ValidationIssue> issues) =>
            issues.GroupBy(issue => issue.Key)
                .ToDictionary(group => group.Key, group => group.Select(issue => issue.Description).ToArray());
    }
}
