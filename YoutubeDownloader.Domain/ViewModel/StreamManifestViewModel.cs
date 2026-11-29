namespace YoutubeDownloader.Domain.ViewModel
{
    public record struct StreamManifestViewModel()
    {
        public required string VideoId { get; init; }
        public required string Title { get; init; }
        public required string ThumbnailUrl { get; init; }
        public IReadOnlyList<DownloadOption> Options { get; init; } = [];
    }
}
