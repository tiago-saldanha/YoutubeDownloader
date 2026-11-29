namespace YoutubeDownloader.Infrastructure.Services
{
    public sealed record DownloadWorkspace(Guid Id, string Path, long OutputLimit);
}
