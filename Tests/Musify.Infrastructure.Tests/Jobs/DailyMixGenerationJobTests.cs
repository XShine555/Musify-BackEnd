using Mediator;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Mixes;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Infrastructure.Jobs;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Jobs
{
    public sealed class DailyMixGenerationJobTests
    {
        readonly IMediator _mediator = Substitute.For<IMediator>();

        void MixGenerationReturns(long userId, GenerateMixesForUserResult result) =>
            _mediator.Send(new GenerateMixesForUserCommand(userId), Arg.Any<CancellationToken>()).Returns(result);

        [Fact]
        public async Task RunAsync_GeneratesOnceForEachUserWithCountedListensEvenWhenOneFails()
        {
            await using var database = await TestDatabase.CreateAsync();
            var frequent = TestEntities.User(1, "frequent");
            var other = TestEntities.User(2, "other");
            var skipped = TestEntities.User(3, "only-skipped-tracks");
            var track = TestEntities.Track(frequent);
            database.AddRange(
                frequent, other, skipped, track,
                TestEntities.ListeningHistory(frequent.Id, track.Id),
                TestEntities.ListeningHistory(frequent.Id, track.Id),
                TestEntities.ListeningHistory(other.Id, track.Id),
                TestEntities.ListeningHistory(skipped.Id, track.Id, isCounted: false));
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
            MixGenerationReturns(frequent.Id, new Failure("No mixes for this user."));
            MixGenerationReturns(other.Id, new Success());
            var job = new DailyMixGenerationJob(database, _mediator, NullLogger<DailyMixGenerationJob>.Instance);

            await job.RunAsync(TestContext.Current.CancellationToken);

            await _mediator.Received(1).Send(new GenerateMixesForUserCommand(frequent.Id), Arg.Any<CancellationToken>());
            await _mediator.Received(1).Send(new GenerateMixesForUserCommand(other.Id), Arg.Any<CancellationToken>());
            await _mediator.DidNotReceive().Send(new GenerateMixesForUserCommand(skipped.Id), Arg.Any<CancellationToken>());
        }
    }
}
