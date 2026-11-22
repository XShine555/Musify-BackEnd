using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.Extensions;
using Musify.Application.Shared.Results;
using Xunit;

namespace Musify.Api.Tests.Extensions
{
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
        public async Task ToHttpResult_NotFound_ReturnsNotFoundWithTheDescription()
        {
            IAppError error = new NotFound("not here");

            var (statusCode, body) = await ExecuteAsync(error.ToHttpResult());

            Assert.Equal(StatusCodes.Status404NotFound, statusCode);
            Assert.Contains("not here", body);
        }

        [Fact]
        public async Task ToHttpResult_Unauthorized_ReturnsUnauthorized()
        {
            IAppError error = new Unauthorized("no token");

            var (statusCode, _) = await ExecuteAsync(error.ToHttpResult());

            Assert.Equal(StatusCodes.Status401Unauthorized, statusCode);
        }

        [Fact]
        public async Task ToHttpResult_Forbidden_ReturnsForbidden()
        {
            IAppError error = new Forbidden("not the owner");

            var (statusCode, _) = await ExecuteAsync(error.ToHttpResult());

            Assert.Equal(StatusCodes.Status403Forbidden, statusCode);
        }

        [Fact]
        public async Task ToHttpResult_Conflict_ReturnsConflictWithTheDescription()
        {
            IAppError error = new Conflict("already removing");

            var (statusCode, body) = await ExecuteAsync(error.ToHttpResult());

            Assert.Equal(StatusCodes.Status409Conflict, statusCode);
            Assert.Contains("already removing", body);
        }

        [Fact]
        public async Task ToHttpResult_Failure_ReturnsProblem500()
        {
            IAppError error = new Failure("boom");

            var (statusCode, _) = await ExecuteAsync(error.ToHttpResult());

            Assert.Equal(StatusCodes.Status500InternalServerError, statusCode);
        }

        [Fact]
        public async Task ToHttpResult_ValidationIssues_ReturnsValidationProblemGroupedByKey()
        {
            IAppError error = new ValidationFailed(
            [
                new ValidationIssue("Name", "Name is required"),
                new ValidationIssue("Name", "Name is too long"),
                new ValidationIssue("Age", "Age must be positive"),
            ]);

            var (statusCode, body) = await ExecuteAsync(error.ToHttpResult());

            Assert.Equal(StatusCodes.Status400BadRequest, statusCode);
            Assert.Contains("Name is required", body);
            Assert.Contains("Age must be positive", body);
        }
    }
}
