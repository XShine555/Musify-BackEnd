namespace Musify.Infrastructure.Jobs
{
    /// <summary>Work done once a day by <see cref="DailyJobRunner{TJob}"/>. It can be repeated without harm.</summary>
    public interface IDailyJob
    {
        Task RunAsync(CancellationToken cancellationToken);
    }
}
