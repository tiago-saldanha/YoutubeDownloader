namespace YoutubeDownloader.Application.Exceptions
{
    public sealed class DownloadLimitException(DownloadLimitReason reason, string message) : Exception(message)
    {
        public DownloadLimitReason Reason { get; } = reason;
    }
}
