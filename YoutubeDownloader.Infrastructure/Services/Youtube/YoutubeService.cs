#nullable enable

using Microsoft.Extensions.Logging;
using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Application.Services;
using YoutubeDownloader.Domain.Commands;
using YoutubeDownloader.Domain.Extensions;
using YoutubeDownloader.Domain.ViewModel;
using YoutubeDownloader.Infrastructure.Helpers;
using YoutubeDownloader.Infrastructure.Interfaces.Cache;
using YoutubeDownloader.Infrastructure.Interfaces.Ffpmeg;
using YoutubeDownloader.Infrastructure.Interfaces.Youtube;
using YoutubeExplode.Common;
using YoutubeExplode.Videos;
using YoutubeExplode.Videos.Streams;

namespace YoutubeDownloader.Infrastructure.Services.Youtube
{
    public class YoutubeService(
        IYoutubeDownloadClient client,
        IFfmpegService ffmpeg,
        IStorageCacheService cache,
        ILogger<YoutubeService> logger) : IYoutubeService
    {
        public async Task<StreamManifestViewModel> DownloadManifestAsync(
            DownloadManifestCommand command, CancellationToken cancellationToken)
        {
            var video = await client.GetVideoAsync(command.Url, cancellationToken);
            var manifest = await client.GetManifestAsync(video.Id, cancellationToken);
            return new StreamManifestViewModel
            {
                VideoId = video.Id,
                Title = video.Title,
                ThumbnailUrl = video.Thumbnails.GetWithHighestResolution().Url,
                Options = GetPlans(manifest.Streams).Select(plan => plan.Option).ToArray()
            };
        }

        public async Task<DownloadFileViewModel> DownloadFileAsync(
            DownloadCommand command, IProgress<double> progress, CancellationToken cancellationToken)
        {
            var videoId = VideoId.Parse(command.VideoId);
            var video = await client.GetVideoAsync($"https://www.youtube.com/watch?v={videoId}", cancellationToken);
            var manifest = await client.GetManifestAsync(videoId, cancellationToken, refresh: true);
            var plan = GetPlans(manifest.Streams).FirstOrDefault(plan =>
                plan.Format == command.Format && plan.Option.Height == command.Height)
                ?? throw new InvalidOperationException("This format or resolution is no longer available. Search again to refresh the options.");

            var filePath = FileSystemManager.CreateFile(plan.Format);
            var workDirectory = Directory.CreateTempSubdirectory("ytd-");
            try
            {
                var audioPath = Path.Combine(workDirectory.FullName, "audio");
                var videoPath = plan.Video switch
                {
                    null => null,
                    { } videoStream when videoStream.Index == plan.Audio.Index => audioPath,
                    _ => Path.Combine(workDirectory.FullName, "video")
                };
                var hasSeparateVideo = videoPath is not null && videoPath != audioPath;
                var audioShare = hasSeparateVideo ? 0.45 : 0.9;

                await client.DownloadStreamAsync(manifest.Streams[plan.Audio.Index], audioPath,
                    new DownloadProgress(progress, 0, audioShare), cancellationToken);
                if (hasSeparateVideo && plan.Video is { } selectedVideo)
                {
                    await client.DownloadStreamAsync(manifest.Streams[selectedVideo.Index], videoPath!,
                        new DownloadProgress(progress, audioShare, 0.9 - audioShare), cancellationToken);
                }

                progress.Report(0.9);
                var stagedFile = Path.Combine(workDirectory.FullName, $"result.{plan.Format}");
                await ffmpeg.WriteAsync(audioPath, videoPath, stagedFile, plan.ConvertAudio, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (new FileInfo(stagedFile).Length == 0)
                    throw new IOException("FFmpeg produced an empty file.");

                File.Move(stagedFile, filePath);
                var download = new DownloadFileViewModel(Guid.NewGuid().ToString(), filePath,
                    $"{video.Title.FormaterName()}.{plan.Format}");
                cache.Store(download);
                progress.Report(1);
                return download;
            }
            catch
            {
                FileSystemManager.RemoveFile(filePath);
                throw;
            }
            finally
            {
                try { workDirectory.Delete(recursive: true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning(ex, "Could not clean up temporary media in {Directory}.", workDirectory.FullName);
                }
            }
        }

        private static IEnumerable<StreamSelection.Plan> GetPlans(IReadOnlyList<IStreamInfo> streams)
            => StreamSelection.GetPlans(streams.Select((stream, index) =>
            {
                var audio = stream as IAudioStreamInfo;
                var video = stream as IVideoStreamInfo;
                return new StreamInfoViewModel(index, stream.Size.MegaBytes, audio?.AudioCodec,
                    video?.VideoCodec, video?.VideoResolution.Height ?? 0, video?.VideoQuality.Framerate ?? 0);
            }).ToArray());

        private sealed class DownloadProgress(IProgress<double> progress, double offset, double scale) : IProgress<double>
        {
            public void Report(double value) => progress.Report(offset + Math.Clamp(value, 0, 1) * scale);
        }
    }
}
