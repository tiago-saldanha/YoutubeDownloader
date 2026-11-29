using YoutubeDownloader.Application.Services;

namespace YoutubeDownloader.Web.Hubs
{
    public interface IDownloadJobsClient
    {
        Task JobUpdated(DownloadJobSnapshot job);
    }
}
