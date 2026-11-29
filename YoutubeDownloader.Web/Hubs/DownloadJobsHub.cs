using Microsoft.AspNetCore.SignalR;
using YoutubeDownloader.Application.Services;

namespace YoutubeDownloader.Web.Hubs
{
    public sealed class DownloadJobsHub : Hub<IDownloadJobsClient>;

    public interface IDownloadJobsClient
    {
        Task JobUpdated(DownloadJobQueue.Snapshot job);
    }
}
