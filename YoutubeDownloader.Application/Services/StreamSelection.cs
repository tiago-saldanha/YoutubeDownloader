using YoutubeDownloader.Domain.Media;
using YoutubeDownloader.Domain.ViewModel;

namespace YoutubeDownloader.Application.Services
{
    public static class StreamSelection
    {
        public static IEnumerable<StreamDownloadPlan> GetPlans(IReadOnlyList<StreamInfoViewModel> streams, bool supportsAv1)
        {
            foreach (var format in MediaContainer.VideoContainers)
            {
                var plans = streams
                    .Select(stream => (Stream: stream, Rank: MediaContainer.GetVideoRank(format, stream.VideoCodec, supportsAv1)))
                    .Where(video => video.Rank > 0 && video.Stream.Height > 0)
                    .GroupBy(video => video.Stream.Height)
                    .OrderByDescending(group => group.Key)
                    .Select(group => SelectBestPlan(format, group, streams))
                    .OfType<StreamDownloadPlan>();

                foreach (var plan in plans)
                    yield return plan;
            }

            var audioOnly = streams.Where(stream => stream.VideoCodec is null && stream.AudioCodec is not null)
                .OrderByDescending(stream => stream.Size)
                .Select(stream => new StreamDownloadPlan(AudioCodec.Mp3, null, stream, false))
                .FirstOrDefault();
            if (audioOnly is not null)
                yield return audioOnly;
        }

        private static StreamDownloadPlan? SelectBestPlan(
            string format, IEnumerable<(StreamInfoViewModel Stream, int Rank)> videos, IReadOnlyList<StreamInfoViewModel> streams)
            => videos
                .SelectMany(video => streams
                    .Where(audio => audio.VideoCodec is null || audio.Index == video.Stream.Index)
                    .Select(audio => new
                    {
                        Video = video,
                        Audio = audio,
                        Preference = MediaContainer.GetAudioPreference(format, audio.AudioCodec)
                    }))
                .Where(candidate => candidate.Preference.Rank > 0)
                .OrderByDescending(candidate => candidate.Video.Rank)
                .ThenByDescending(candidate => candidate.Preference.Rank)
                .ThenByDescending(candidate => candidate.Video.Stream.Framerate)
                .ThenByDescending(candidate => candidate.Video.Stream.Size)
                .ThenByDescending(candidate => candidate.Audio.Size)
                .Select(candidate => new StreamDownloadPlan(
                    format, candidate.Video.Stream, candidate.Audio, candidate.Preference.ConvertAudio))
                .FirstOrDefault();
    }
}
