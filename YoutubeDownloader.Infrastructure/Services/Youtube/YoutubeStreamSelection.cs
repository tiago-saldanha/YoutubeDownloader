using YoutubeDownloader.Application.Services;
using YoutubeDownloader.Domain.ViewModel;
using YoutubeExplode.Videos.Streams;

namespace YoutubeDownloader.Infrastructure.Services.Youtube
{
    internal sealed class YoutubeStreamSelection(IReadOnlyList<IStreamInfo> streams)
    {
        public IEnumerable<StreamDownloadPlan> GetPlans(bool supportsAv1)
        {
            var streamInfo = streams.Select((stream, index) =>
            {
                var audio = stream as IAudioStreamInfo;
                var video = stream as IVideoStreamInfo;
                return new StreamInfoViewModel(index, stream.Size.MegaBytes, audio?.AudioCodec,
                    video?.VideoCodec, video?.VideoResolution.Height ?? 0, video?.VideoQuality.Framerate ?? 0,
                    video?.VideoQuality.Label);
            });

            return StreamSelection.GetPlans([.. streamInfo], supportsAv1);
        }

        public IStreamInfo GetAudio(StreamDownloadPlan plan) => streams[plan.Audio.Index];

        public IStreamInfo? GetSeparateVideo(StreamDownloadPlan plan)
            => plan.Video is { } video && video.Index != plan.Audio.Index ? streams[video.Index] : null;

        public long GetInputBytes(StreamDownloadPlan plan)
            => checked(GetAudio(plan).Size.Bytes + (GetSeparateVideo(plan)?.Size.Bytes ?? 0));
    }
}
