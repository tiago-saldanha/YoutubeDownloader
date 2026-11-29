#nullable enable

using YoutubeDownloader.Domain.ViewModel;

namespace YoutubeDownloader.Application.Services
{
    public static class StreamSelection
    {
        public static IEnumerable<Plan> GetPlans(IReadOnlyList<StreamInfoViewModel> streams)
        {
            foreach (var format in new[] { "mp4", "webm", "mkv" })
            {
                var compatibleVideo = streams
                    .Where(stream => VideoRank(format, stream.VideoCodec) > 0 && stream.Height > 0)
                    .GroupBy(stream => stream.Height)
                    .OrderByDescending(group => group.Key);

                foreach (var quality in compatibleVideo)
                {
                    var plan = (from video in quality
                                from audio in streams
                                where audio.VideoCodec is null || audio.Index == video.Index
                                let audioRank = AudioRank(format, audio.AudioCodec)
                                where audioRank > 0
                                orderby VideoRank(format, video.VideoCodec) descending,
                                        audioRank descending,
                                        video.Framerate descending, video.Size descending, audio.Size descending
                                select new Plan(format, video, audio, format == "mp4" && audioRank == 1))
                        .FirstOrDefault();

                    if (plan is not null)
                        yield return plan;
                }
            }

            var audioOnly = streams.Where(stream => stream.VideoCodec is null && stream.AudioCodec is not null)
                .OrderByDescending(stream => stream.Size)
                .Select(stream => new Plan("mp3", null, stream, false))
                .FirstOrDefault();
            if (audioOnly is not null)
                yield return audioOnly;
        }

        private static int VideoRank(string format, string? codec)
        {
            var family = codec?.Split('.', 2)[0].ToLowerInvariant();
            return (format, family) switch
            {
                ("mp4", "avc1" or "avc3" or "h264") => 1,
                ("webm", "vp9" or "vp09") => 3,
                ("webm", "av01") => 2,
                ("webm", "vp8" or "vp08") => 1,
                ("mkv", "avc1" or "avc3" or "h264" or "vp8" or "vp08" or "vp9" or "vp09" or "av01" or "hvc1" or "hev1") => 1,
                _ => 0
            };
        }

        private static int AudioRank(string format, string? codec)
        {
            var normalized = codec?.ToLowerInvariant() ?? string.Empty;
            return (format, normalized) switch
            {
                ("mp4", "mp4a.40.2" or "aac") => 2,
                ("mp4", "opus" or "vorbis") => 1,
                ("mp4", _) when normalized.StartsWith("mp4a.", StringComparison.Ordinal) => 1,
                ("webm", "opus") => 2,
                ("webm", "vorbis") => 1,
                ("mkv", "opus" or "vorbis" or "aac" or "mp3" or "flac" or "ac-3" or "ec-3") => 1,
                ("mkv", _) when normalized.StartsWith("mp4a.", StringComparison.Ordinal) => 1,
                _ => 0
            };
        }

        public sealed record Plan(string Format, StreamInfoViewModel? Video, StreamInfoViewModel Audio, bool ConvertAudio)
        {
            public DownloadOption Option => new(
                Format,
                Video?.Height,
                Audio.Size + (Video is { } video && video.Index != Audio.Index ? video.Size : 0));
        }
    }
}
