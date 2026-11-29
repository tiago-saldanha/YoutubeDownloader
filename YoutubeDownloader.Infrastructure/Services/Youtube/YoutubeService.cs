#nullable enable

using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Application.Services;
using YoutubeDownloader.Domain.Commands;
using YoutubeDownloader.Domain.Extensions;
using YoutubeDownloader.Domain.ViewModel;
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
        DownloadStorage storage) : IYoutubeService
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
                Options = GetPlans(manifest.Streams).Select(plan => plan.Option with
                {
                    ExceedsStorageLimit = !storage.CanFitInput(GetInputBytes(plan, manifest.Streams))
                }).ToArray()
            };
        }

        public async Task<DownloadFileViewModel> DownloadFileAsync(
            DownloadCommand command, Guid ownerId, IProgress<double> progress, CancellationToken cancellationToken)
        {
            var videoId = VideoId.Parse(command.VideoId);
            var video = await client.GetVideoAsync($"https://www.youtube.com/watch?v={videoId}", cancellationToken);
            var manifest = await client.GetManifestAsync(videoId, cancellationToken, refresh: true);
            var plan = GetPlans(manifest.Streams).FirstOrDefault(plan =>
                plan.Format == command.Format && plan.Option.Height == command.Height)
                ?? throw new InvalidOperationException("This format or resolution is no longer available. Search again to refresh the options.");

            var audio = manifest.Streams[plan.Audio.Index];
            var videoStream = GetSeparateVideo(plan, manifest.Streams);
            var workspace = storage.CreateWorkspace(GetInputBytes(plan, manifest.Streams));
            try
            {
                var audioPath = Path.Combine(workspace.Path, "audio");
                var videoPath = plan.Video switch
                {
                    null => null,
                    { } track when track.Index == plan.Audio.Index => audioPath,
                    _ => Path.Combine(workspace.Path, "video")
                };
                var hasSeparateVideo = videoPath is not null && videoPath != audioPath;
                var audioShare = hasSeparateVideo ? 0.45 : 0.9;

                await client.DownloadStreamAsync(audio, audioPath,
                    new StreamDownloadProgress(progress, 0, audioShare), cancellationToken);
                if (videoStream is not null)
                {
                    await client.DownloadStreamAsync(videoStream, videoPath!,
                        new StreamDownloadProgress(progress, audioShare, 0.9 - audioShare), cancellationToken);
                }

                progress.Report(0.9);
                var stagedFile = Path.Combine(workspace.Path, $"result.{plan.Format}");
                await ffmpeg.WriteAsync(audioPath, videoPath, stagedFile, plan.ConvertAudio, workspace.OutputLimit, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                var download = storage.Publish(workspace, ownerId, plan.Format, $"{video.Title.FormaterName()}.{plan.Format}");
                progress.Report(1);
                return download with { Title = video.Title };
            }
            finally
            {
                storage.Finish(workspace);
            }
        }

        private static long GetInputBytes(StreamDownloadPlan plan, IReadOnlyList<IStreamInfo> streams)
            => checked(streams[plan.Audio.Index].Size.Bytes + (GetSeparateVideo(plan, streams)?.Size.Bytes ?? 0));

        private static IStreamInfo? GetSeparateVideo(StreamDownloadPlan plan, IReadOnlyList<IStreamInfo> streams)
            => plan.Video is { } video && video.Index != plan.Audio.Index ? streams[video.Index] : null;

        private static IEnumerable<StreamDownloadPlan> GetPlans(IReadOnlyList<IStreamInfo> streams)
            => StreamSelection.GetPlans(streams.Select((stream, index) =>
            {
                var audio = stream as IAudioStreamInfo;
                var video = stream as IVideoStreamInfo;
                return new StreamInfoViewModel(index, stream.Size.MegaBytes, audio?.AudioCodec,
                    video?.VideoCodec, video?.VideoResolution.Height ?? 0, video?.VideoQuality.Framerate ?? 0);
            }).ToArray());
    }
}
