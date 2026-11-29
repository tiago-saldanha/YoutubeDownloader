namespace YoutubeDownloader.Application.Services
{
    public sealed record DownloadJobCompletion(bool KeepDownload, Task CancellationCallbacks);
}
