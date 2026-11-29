using YoutubeExplode.Videos;
using YoutubeExplode.Videos.Streams;

namespace YoutubeDownloader.Infrastructure.Interfaces.Youtube
{
    public interface IYoutubeDownloadClient
    {
        Task<Video> GetVideoAsync(string url, CancellationToken cancellationToken);
        Task<StreamManifest> GetManifestAsync(string videoId, CancellationToken cancellationToken, bool refresh = false);
        Task DownloadStreamAsync(IStreamInfo streamInfo, string filePath, IProgress<double> progress, CancellationToken cancellationToken);
    }
}
