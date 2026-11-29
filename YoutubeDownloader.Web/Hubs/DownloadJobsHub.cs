using Microsoft.AspNetCore.SignalR;

namespace YoutubeDownloader.Web.Hubs
{
    public sealed class DownloadJobsHub : Hub<IDownloadJobsClient>;
}
