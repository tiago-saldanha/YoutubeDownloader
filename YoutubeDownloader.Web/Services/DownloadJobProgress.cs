using YoutubeDownloader.Application.Services;

namespace YoutubeDownloader.Web.Services
{
    internal sealed class DownloadJobProgress(DownloadJobQueue queue, DownloadJob job) : IProgress<double>
    {
        public void Report(double value) => queue.Report(job, value);
    }
}
