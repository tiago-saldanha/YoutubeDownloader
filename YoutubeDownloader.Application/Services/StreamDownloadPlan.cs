using YoutubeDownloader.Domain.ViewModel;

namespace YoutubeDownloader.Application.Services
{
    public sealed record StreamDownloadPlan(string Format, StreamInfoViewModel? Video, StreamInfoViewModel Audio, bool ConvertAudio)
    {
        public DownloadOption Option => new(
            Format,
            Video?.Height,
            Audio.Size + (Video is { } video && video.Index != Audio.Index ? video.Size : 0))
        {
            QualityLabel = Video?.QualityLabel
        };
    }
}
