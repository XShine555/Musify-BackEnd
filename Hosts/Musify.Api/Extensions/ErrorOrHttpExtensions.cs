using ErrorOr;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace Musify.Api.Extensions
{
    public static class ErrorOrHttpExtensions
    {
        public static IResult ToHttpResult<T>(this ErrorOr<T> result)
        {
            if (result.IsError)
                return Problem(result.Errors);

            return typeof(T) == typeof(Success) ? Results.NoContent() : Results.Ok(result.Value);
        }

        public static IResult ToHttpResult<T, TResponse>(this ErrorOr<T> result, Func<T, TResponse> map)
        {
            if (result.IsError)
                return Problem(result.Errors);

            return Results.Ok(map(result.Value));
        }

        public static IResult ToCreatedResult<T>(this ErrorOr<T> result, Func<T, string> locationFactory)
        {
            if (result.IsError)
                return Problem(result.Errors);

            return Results.Created(locationFactory(result.Value), result.Value);
        }

        public static IResult ToCreatedResult<T, TResponse>(
            this ErrorOr<T> result,
            Func<T, TResponse> map,
            Func<TResponse, string> locationFactory)
        {
            if (result.IsError)
                return Problem(result.Errors);

            var response = map(result.Value);
            return Results.Created(locationFactory(response), response);
        }

        static IResult Problem(List<Error> errors)
        {
            if (errors.All(error => error.Type == ErrorType.Validation))
            {
                return Results.ValidationProblem(ToValidationDictionary(errors));
            }

            var error = errors[0];
            return error.Type switch
            {
                ErrorType.NotFound => Results.NotFound(error.Description),
                ErrorType.Unauthorized => Results.Unauthorized(),
                ErrorType.Forbidden => Results.StatusCode(StatusCodes.Status403Forbidden),
                ErrorType.Conflict => Results.Conflict(error.Description),
                _ => Results.Problem(error.Description)
            };
        }

        static Dictionary<string, string[]> ToValidationDictionary(IEnumerable<Error> errors) =>
            errors.GroupBy(error => string.IsNullOrEmpty(error.Code) ? "general" : error.Code)
                .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray());
    }
}
