#nullable enable

namespace YoutubeDownloader.Application.Services
{
    public sealed record DownloadJobSnapshot(Guid Id, string VideoId, string Format, int? Height, DownloadJobState State, int Progress,
        DateTimeOffset CreatedAt, DateTimeOffset? FinishedAt, Guid? DownloadId, DateTimeOffset? DownloadExpiresAt, string? Title, string? Error, long Revision);
}
