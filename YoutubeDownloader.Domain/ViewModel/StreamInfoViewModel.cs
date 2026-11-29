namespace YoutubeDownloader.Domain.ViewModel
{
    public readonly record struct StreamInfoViewModel(
        int Index,
        double Size,
        string? AudioCodec,
        string? VideoCodec,
        int Height,
        int Framerate,
        string? QualityLabel = null);
}
