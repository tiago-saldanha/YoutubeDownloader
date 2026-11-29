using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Domain.Commands;
using YoutubeDownloader.Domain.ViewModel;
using YoutubeDownloader.Infrastructure.Interfaces.Ffpmeg;
using YoutubeDownloader.Infrastructure.Interfaces.Youtube;
using YoutubeExplode.Common;
using YoutubeExplode.Videos;

namespace YoutubeDownloader.Infrastructure.Services.Youtube
{
    public class YoutubeService(
        IYoutubeDownloadClient client,
        IFfmpegService ffmpeg,
        DownloadStorage storage) : IYoutubeService
    {
        private readonly YoutubeDownloadProcessor _downloads = new(client, ffmpeg, storage);

        public async Task<StreamManifestViewModel> DownloadManifestAsync(
            DownloadManifestCommand command, CancellationToken cancellationToken)
        {
            var video = await client.GetVideoAsync(command.Url, cancellationToken);
            var manifest = await client.GetManifestAsync(video.Id, cancellationToken);
            var streams = new YoutubeStreamSelection(manifest.Streams);
            return new StreamManifestViewModel
            {
                VideoId = video.Id,
                Title = video.Title,
                ThumbnailUrl = video.Thumbnails.GetWithHighestResolution().Url,
                Options =
                [
                    .. streams.GetPlans(ffmpeg.SupportsAv1).Select(plan => plan.Option with
                    {
                        ExceedsStorageLimit = !storage.CanFitInput(streams.GetInputBytes(plan))
                    })
                ]
            };
        }

        public async Task<DownloadFileViewModel> DownloadFileAsync(
            DownloadCommand command, Guid ownerId, IProgress<double> progress, CancellationToken cancellationToken)
        {
            var videoId = VideoId.Parse(command.VideoId);
            var video = await client.GetVideoAsync($"https://www.youtube.com/watch?v={videoId}", cancellationToken);
            var manifest = await client.GetManifestAsync(videoId, cancellationToken, refresh: true);
            var streams = new YoutubeStreamSelection(manifest.Streams);
            var plan = streams.GetPlans(ffmpeg.SupportsAv1).FirstOrDefault(plan =>
                plan.Format == command.Format && plan.Video?.Height == command.Height)
                ?? throw new InvalidOperationException("This format or resolution is no longer available. Search again to refresh the options.");

            return await _downloads.DownloadAsync(streams, plan, video.Title, ownerId, progress, cancellationToken);
        }
    }
}
