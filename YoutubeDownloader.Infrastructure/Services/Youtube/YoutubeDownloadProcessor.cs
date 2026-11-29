using YoutubeDownloader.Application.Services;
using YoutubeDownloader.Domain.Extensions;
using YoutubeDownloader.Domain.ViewModel;
using YoutubeDownloader.Infrastructure.Interfaces.Ffpmeg;
using YoutubeDownloader.Infrastructure.Interfaces.Youtube;

namespace YoutubeDownloader.Infrastructure.Services.Youtube
{
    internal sealed class YoutubeDownloadProcessor(
        IYoutubeDownloadClient client,
        IFfmpegService ffmpeg,
        DownloadStorage storage)
    {
        public async Task<DownloadFileViewModel> DownloadAsync(
            YoutubeStreamSelection streams,
            StreamDownloadPlan plan,
            string title,
            Guid ownerId,
            IProgress<double> progress,
            CancellationToken cancellationToken)
        {
            var workspace = storage.CreateWorkspace(streams.GetInputBytes(plan));
            try
            {
                var audioPath = Path.Combine(workspace.Path, "audio");
                var videoStream = streams.GetSeparateVideo(plan);
                const double downloadShare = 0.9;
                var audioShare = videoStream is null ? downloadShare : downloadShare / 2;

                await client.DownloadStreamAsync(streams.GetAudio(plan), audioPath,
                    new StreamDownloadProgress(progress, 0, audioShare), cancellationToken);
                string? videoPath = null;
                if (videoStream is not null)
                {
                    videoPath = Path.Combine(workspace.Path, "video");
                    await client.DownloadStreamAsync(videoStream, videoPath,
                        new StreamDownloadProgress(progress, audioShare, downloadShare - audioShare), cancellationToken);
                }

                progress.Report(downloadShare);
                var stagedFile = Path.Combine(workspace.Path, $"result.{plan.Format}");
                var ffmpegVideoPath = plan.Video is null ? null : videoPath ?? audioPath;
                await ffmpeg.WriteAsync(audioPath, ffmpegVideoPath, stagedFile, plan.ConvertAudio, workspace.OutputLimit, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                var download = storage.Publish(workspace, ownerId, plan.Format, $"{title.FormaterName()}.{plan.Format}");
                progress.Report(1);
                return download with { Title = title };
            }
            finally
            {
                storage.Finish(workspace);
            }
        }
    }
}
