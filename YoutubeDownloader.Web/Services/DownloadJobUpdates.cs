using Microsoft.AspNetCore.SignalR;
using YoutubeDownloader.Application.Services;
using YoutubeDownloader.Web.Hubs;

namespace YoutubeDownloader.Web.Services
{
    public sealed class DownloadJobUpdates(
        DownloadJobQueue queue,
        IHubContext<DownloadJobsHub> hub,
        ILogger<DownloadJobUpdates> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var batch = await queue.TakeChangesAsync(stoppingToken);
                foreach (var change in batch)
                {
                    if (stoppingToken.IsCancellationRequested)
                        return;

                    using var send = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    send.CancelAfter(TimeSpan.FromSeconds(3));
                    try
                    {
                        await hub.Clients.User(change.OwnerId.ToString())
                            .SendAsync(nameof(IDownloadJobsClient.JobUpdated), change.Snapshot, send.Token);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Could not deliver an update for job {JobId}.", change.Snapshot.Id);
                    }
                }
            }
        }
    }
}
