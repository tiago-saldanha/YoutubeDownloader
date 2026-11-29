namespace YoutubeDownloader.Domain.ViewModel
{
    public readonly record struct DownloadOption(string Format, int? Height, double EstimatedInputSize)
    {
        public string? QualityLabel { get; init; }
        public bool ExceedsStorageLimit { get; init; }
    }
}
