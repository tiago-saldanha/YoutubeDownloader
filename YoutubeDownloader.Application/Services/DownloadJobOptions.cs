namespace YoutubeDownloader.Application.Services
{
    public sealed class DownloadJobOptions
    {
        public int QueueCapacity { get; init; } = 16;
        public int Workers { get; init; } = 2;
        public int PerSession { get; init; } = 2;
        public int MaxTrackedJobs { get; init; } = 4096;
        public TimeSpan ExecutionTimeout { get; init; } = TimeSpan.FromMinutes(10);
    }
}
