namespace YoutubeDownloader.Application.Exceptions
{
    public enum DownloadLimitReason
    {
        JobStorageLimit,
        ServerStorageUnavailable,
        SourceSizeChanged
    }
}
