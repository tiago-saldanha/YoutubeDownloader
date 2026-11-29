using Microsoft.Extensions.Logging;
using YoutubeDownloader.Domain.Commands;
using YoutubeDownloader.Domain.Extensions;
using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Domain.ViewModel;
using YoutubeDownloader.Infrastructure.Helpers;
using YoutubeDownloader.Infrastructure.Interfaces.Cache;
using YoutubeDownloader.Infrastructure.Interfaces.Youtube;
using YoutubeExplode.Common;
using YoutubeExplode.Videos.Streams;

namespace YoutubeDownloader.Infrastructure.Services.Youtube
{
    public class YoutubeService(
        IYoutubeDownloadClient client,
        IStorageCacheService cache,
        ILogger<YoutubeService> logger) : IYoutubeService
    {
        public async Task<StreamManifestViewModel> DownloadManifestAsync(
            DownloadManifestCommand command,
            CancellationToken cancellationToken)
        {
            var video = await client.GetVideoAsync(command.Url, cancellationToken);
            var thumbnail = video.Thumbnails.GetWithHighestResolution().Url;
            var manifest = await client.GetManifestAsync(video.Id, cancellationToken);
            return new StreamManifestViewModel
            {
                VideoId = video.Id,
                Title = video.Title,
                ThumbnailUrl = thumbnail,
                Streams = manifest.Streams
                    .OrderByDescending(stream => stream is IVideoStreamInfo videoStream ? videoStream.VideoCodec : stream.Container.Name)
                    .ThenByDescending(stream => stream.Container.Name)
                    .ThenByDescending(stream => stream.Size)
                    .Select(MapStream)
                    .ToArray()
            };
        }

        public async Task<DownloadFileViewModel> DownloadFileAsync(
            DownloadCommand command,
            IProgress<double> progress,
            CancellationToken cancellationToken)
        {
            return command.IsAudioOnly
                   ? await DownloadAudioFileAsync(command, progress, cancellationToken)
                   : await DownloadVideoFileAsync(command, progress, cancellationToken);
        }

        private async Task<DownloadFileViewModel> DownloadAudioFileAsync(
            DownloadCommand command,
            IProgress<double> progress,
            CancellationToken cancellationToken)
        {
            var manifest = await client.GetManifestAsync(command.VideoId, cancellationToken);
            var audioStream = GetAudioStream(manifest, s => s.AudioCodec == command.AudioCodec && s.Container.Name == command.ContainerName, command.Title);
            var filePath = FileSystemManager.CreateFile(audioStream.Container.Name);

            await client.DownloadAudioAsync(audioStream, filePath, progress, cancellationToken);
            var download = CreateDownloadFile(filePath, command.Title, audioStream.Container.Name);
            cache.Store(download);

            return download;
        }

        private async Task<DownloadFileViewModel> DownloadVideoFileAsync(
            DownloadCommand command,
            IProgress<double> progress,
            CancellationToken cancellationToken)
        {
            var manifest = await client.GetManifestAsync(command.VideoId, cancellationToken);
            var audioStream = GetAudioStream(manifest, s => s.Container.Name == command.ContainerName, command.Title);
            var videoStream = GetVideoStream(manifest, command);

            var filePath = FileSystemManager.CreateFile(audioStream.Container.Name);

            await client.DownloadVideoAsync(audioStream, videoStream, filePath, progress, cancellationToken);
            var download = CreateDownloadFile(filePath, command.Title, audioStream.Container.Name);
            cache.Store(download);

            return download;
        }

        private static StreamInfoViewModel MapStream(IStreamInfo stream)
        {
            var info = new StreamInfoViewModel
            {
                ContainerName = stream.Container.Name,
                Size = stream.Size.MegaBytes
            };

            return stream switch
            {
                IAudioStreamInfo audio => info with { AudioCodec = audio.AudioCodec, IsAudioOnly = true },
                IVideoStreamInfo video => info with { Resolution = video.VideoQuality.Label, VideoCodec = video.VideoCodec },
                _ => info
            };
        }

        private static DownloadFileViewModel CreateDownloadFile(string filePath, string title, string extension)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("The downloaded file was not found.", filePath);

            return new DownloadFileViewModel(
                Guid.NewGuid().ToString(),
                filePath,
                $"{title.FormaterName()}.{extension}");
        }

        private VideoOnlyStreamInfo GetVideoStream(StreamManifest manifest, DownloadCommand command)
        {
            logger.LogInformation(
                "Selecting video stream. Resolution: {Resolution}, Container: {Container}.",
                command.Resolution,
                command.ContainerName);

            Func<VideoOnlyStreamInfo, bool> filter = command.ContainerName.Contains("mp4")
                ? s => s.VideoCodec.StartsWith("avc1")
                : s => s.Container.Name == command.ContainerName;

            var candidates = manifest
                .GetVideoOnlyStreams()
                .Where(s => s.VideoQuality.Label.Contains(command.Resolution))
                .ToList();

            var videoStream = candidates
                .Where(filter)
                .OrderByDescending(s => s.Size)
                .FirstOrDefault();

            if (videoStream == null)
            {
                logger.LogWarning("H264/Preferred codec not found, using fallback from candidates.");

                videoStream = candidates
                    .OrderByDescending(s => s.Size)
                    .FirstOrDefault();
            }

            if (videoStream != null)
            {
                logger.LogInformation(
                    "Video stream selected. Container: {Container}, Quality: {Quality}, Codec: {Codec}.",
                    videoStream.Container.Name,
                    videoStream.VideoQuality.Label,
                    videoStream.VideoCodec);
            }

            return videoStream;
        }

        private IStreamInfo GetAudioStream(
            StreamManifest manifest,
            Func<AudioOnlyStreamInfo, bool> predicate,
            string title)
        {
            logger.LogInformation("Selecting audio stream for video '{title}'.", title);

            var audioStream = manifest
                .GetAudioOnlyStreams()
                .Where(predicate)
                .OrderByDescending(s => s.Size)
                .First() ??
                    GetBestAudioStreamInfo(manifest);

            logger.LogInformation("Audio stream selected. Container: {Container}.", audioStream.Container.Name);
            return audioStream;
        }

        private static IStreamInfo GetBestAudioStreamInfo(StreamManifest manifest)
            => manifest.GetAudioOnlyStreams().GetWithHighestBitrate();
    }
}
