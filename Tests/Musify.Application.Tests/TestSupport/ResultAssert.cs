using Musify.Application.Shared.Results;
using Xunit;

namespace Musify.Application.Tests.TestSupport
{
    public static class ResultAssert
    {
        public static T AssertSuccess<T>(this IAppResult<T> result)
        {
            if (result.Value is IAppError error)
                Assert.Fail($"Expected a success but got {error.GetType().Name}: {error.Description}");

            return (T)result.Value!;
        }

        public static TError AssertError<TError>(this IAppResult result)
            where TError : IAppError
        {
            return Assert.IsAssignableFrom<TError>(result.Value);
        }
    }
}
