#nullable enable

namespace YoutubeDownloader.Domain.ViewModel
{
    public readonly record struct DownloadFileViewModel(Guid Id, DateTimeOffset ExpiresAt, string? Title = null);
}
