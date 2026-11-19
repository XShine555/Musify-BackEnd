using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.Extensions;
using Musify.Application.Shared.Results;
using Xunit;

namespace Musify.Api.Tests.Extensions
{
    public union StringResult(string, NotFound, Unauthorized, Forbidden, Conflict, Failure, ValidationFailed) : IAppResult<string>;

    public union SuccessResult(Success, NotFound, Failure) : IAppResult<Success>;

    public sealed class ResultHttpExtensionsTests
    {
        static readonly IServiceProvider _services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();

        sealed record ExecutionResult(int StatusCode, string Body);

        static async Task<ExecutionResult> ExecuteAsync(IResult result)
        {
            var context = new DefaultHttpContext { RequestServices = _services };
            var bodyStream = new MemoryStream();
            context.Response.Body = bodyStream;

            await result.ExecuteAsync(context);

            bodyStream.Position = 0;
            using var reader = new StreamReader(bodyStream);
            return new ExecutionResult(context.Response.StatusCode, await reader.ReadToEndAsync());
        }

        [Fact]
        public async Task ToHttpResult_Success_ReturnsNoContent()
        {
            SuccessResult result = new Success();

            var (statusCode, _) = await ExecuteAsync(result.ToHttpResult());

            Assert.Equal(StatusCodes.Status204NoContent, statusCode);
        }

        [Fact]
        public async Task ToHttpResult_Value_ReturnsOkWithTheValue()
        {
            StringResult result = "hello";

            var (statusCode, body) = await ExecuteAsync(result.ToHttpResult());

            Assert.Equal(StatusCodes.Status200OK, statusCode);
            Assert.Contains("hello", body);
        }

        [Fact]
        public async Task ToHttpResult_NotFound_ReturnsNotFoundWithTheDescription()
        {
            StringResult result = new NotFound("not here");

            var (statusCode, body) = await ExecuteAsync(result.ToHttpResult());

            Assert.Equal(StatusCodes.Status404NotFound, statusCode);
            Assert.Contains("not here", body);
        }

        [Fact]
        public async Task ToHttpResult_Unauthorized_ReturnsUnauthorized()
        {
            StringResult result = new Unauthorized("no token");

            var (statusCode, _) = await ExecuteAsync(result.ToHttpResult());

            Assert.Equal(StatusCodes.Status401Unauthorized, statusCode);
        }

        [Fact]
        public async Task ToHttpResult_Forbidden_ReturnsForbidden()
        {
            StringResult result = new Forbidden("not the owner");

            var (statusCode, _) = await ExecuteAsync(result.ToHttpResult());

            Assert.Equal(StatusCodes.Status403Forbidden, statusCode);
        }

        [Fact]
        public async Task ToHttpResult_Conflict_ReturnsConflict()
        {
            StringResult result = new Conflict("already removing");

            var (statusCode, _) = await ExecuteAsync(result.ToHttpResult());

            Assert.Equal(StatusCodes.Status409Conflict, statusCode);
        }

        [Fact]
        public async Task ToHttpResult_Failure_ReturnsProblem500()
        {
            StringResult result = new Failure("boom");

            var (statusCode, _) = await ExecuteAsync(result.ToHttpResult());

            Assert.Equal(StatusCodes.Status500InternalServerError, statusCode);
        }

        [Fact]
        public async Task ToHttpResult_ValidationIssues_ReturnsValidationProblemGroupedByKey()
        {
            StringResult result = new ValidationFailed(
            [
                new ValidationIssue("Name", "Name is required"),
                new ValidationIssue("Name", "Name is too long"),
                new ValidationIssue("Age", "Age must be positive"),
            ]);

            var (statusCode, body) = await ExecuteAsync(result.ToHttpResult());

            Assert.Equal(StatusCodes.Status400BadRequest, statusCode);
            Assert.Contains("Name is required", body);
            Assert.Contains("Age must be positive", body);
        }

        [Fact]
        public async Task ToCreatedResult_Success_ReturnsCreatedAtTheGivenLocation()
        {
            StringResult result = "the-id";

            var context = new DefaultHttpContext { RequestServices = _services, Response = { Body = new MemoryStream() } };
            await result.ToCreatedResult(value => $"/things/{value}").ExecuteAsync(context);

            Assert.Equal(StatusCodes.Status201Created, context.Response.StatusCode);
            Assert.Equal("/things/the-id", context.Response.Headers.Location);
        }

        [Fact]
        public async Task ToCreatedResult_Error_ReturnsTheMappedErrorStatus()
        {
            StringResult result = new Conflict("already exists");

            var (statusCode, _) = await ExecuteAsync(result.ToCreatedResult(value => $"/things/{value}"));

            Assert.Equal(StatusCodes.Status409Conflict, statusCode);
        }
    }
}
