#nullable enable

namespace YoutubeDownloader.Application.Services
{
    public sealed record DownloadJobChange(Guid OwnerId, DownloadJobSnapshot Snapshot);
}
