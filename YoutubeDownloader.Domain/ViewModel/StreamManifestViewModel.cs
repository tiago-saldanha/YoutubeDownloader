namespace YoutubeDownloader.Domain.ViewModel
{
    public record struct StreamManifestViewModel()
    {
        public string VideoId { get; init; }
        public string Title { get; init; }
        public string ThumbnailUrl { get; init; }
        public IEnumerable<StreamInfoViewModel> Streams { get; init; } = [];
    }
}
