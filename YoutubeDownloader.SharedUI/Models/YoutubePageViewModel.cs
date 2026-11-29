using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Domain.Commands;
using YoutubeDownloader.Domain.ViewModel;

namespace YoutubeDownloader.SharedUI.Models
{
    public class YoutubePageViewModel
    {
        private StreamManifestViewModel _manifest = new();

        public string Url { get; set; } = string.Empty;
        public string Title => _manifest.Title;
        public string ThumbnailUrl => _manifest.ThumbnailUrl;
        public IReadOnlyList<DownloadOption> Options => _manifest.Options;
        public bool HasResults => Options.Count > 0;

        public async Task SearchAsync(IYoutubeAppService service, CancellationToken cancellationToken)
        {
            _manifest = await service.DownloadManifestAsync(new DownloadManifestCommand(Url), cancellationToken);
            if (HasResults)
                Url = string.Empty;
        }

        public void ClearStreams() => _manifest = new StreamManifestViewModel();

        public DownloadCommand GetDownloadCommand(DownloadOption option)
            => new(_manifest.VideoId, option.Format, option.Height);
    }
}
