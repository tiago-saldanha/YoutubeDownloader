namespace YoutubeDownloader.Application.Exceptions
{
    public sealed class DownloadLimitException(string message) : Exception(message);
}
