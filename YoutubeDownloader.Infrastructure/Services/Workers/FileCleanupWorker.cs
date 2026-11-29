using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace YoutubeDownloader.Infrastructure.Services.Workers
{
    public sealed class FileCleanupWorker(DownloadStorage storage, ILogger<FileCleanupWorker> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
            do
            {
                try { storage.Sweep(); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning(ex, "Could not scan the download directory. Will retry.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
