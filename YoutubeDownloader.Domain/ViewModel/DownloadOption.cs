namespace YoutubeDownloader.Domain.ViewModel
{
    public readonly record struct DownloadOption(string Format, int? Height, double EstimatedInputSize);
}
