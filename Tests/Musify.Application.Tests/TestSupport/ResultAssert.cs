using System.Runtime.CompilerServices;
using Musify.Application.Shared.Results;
using Xunit;

namespace Musify.Application.Tests.TestSupport
{
    public static class ResultAssert
    {
        public static void AssertSuccess(this IUnion result)
        {
            if (result.Value is IAppError error)
                Assert.Fail($"Expected a success but got {error.GetType().Name}: {error.Description}");
        }

        // The union does not carry its success type, so callers name it: result.AssertSuccess<AlbumApplicationResponse>().
        public static T AssertSuccess<T>(this IUnion result)
        {
            AssertSuccess(result);

            return Assert.IsAssignableFrom<T>(result.Value);
        }

        public static TError AssertError<TError>(this IUnion result)
            where TError : IAppError
        {
            return Assert.IsAssignableFrom<TError>(result.Value);
        }
    }
}
