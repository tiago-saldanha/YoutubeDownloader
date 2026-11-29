namespace YoutubeDownloader.Domain.Media
{
    public static class MediaContainer
    {
        public const string Mp4 = "mp4";
        public const string WebM = "webm";
        public const string Mkv = "mkv";

        public static IReadOnlyList<string> VideoContainers { get; } = Array.AsReadOnly(new[] { Mp4, WebM, Mkv });

        public static int GetVideoRank(string container, string? codec, bool supportsAv1)
            => (container, VideoCodec.GetFamily(codec)) switch
            {
                (_, VideoCodec.Av1) when !supportsAv1 => 0,
                (Mp4, VideoCodec.H264) => 2,
                (Mp4, VideoCodec.Av1) => 1,
                (WebM, VideoCodec.Vp9) => 3,
                (WebM, VideoCodec.Av1) => 2,
                (WebM, VideoCodec.Vp8) => 1,
                (Mkv, VideoCodec.H264 or VideoCodec.Vp8 or VideoCodec.Vp9 or VideoCodec.Av1 or VideoCodec.Hevc) => 1,
                _ => 0
            };

        public static (int Rank, bool ConvertAudio) GetAudioPreference(string container, string? codec)
            => (container, AudioCodec.Normalize(codec)) switch
            {
                (Mp4, AudioCodec.Aac) => (2, false),
                (Mp4, AudioCodec.Opus or AudioCodec.Vorbis) => (1, true),
                (Mp4, _) when AudioCodec.IsMpeg4Audio(codec) => (1, true),
                (WebM, AudioCodec.Opus) => (2, false),
                (WebM, AudioCodec.Vorbis) => (1, false),
                (Mkv, AudioCodec.Opus or AudioCodec.Vorbis or AudioCodec.Aac or AudioCodec.Mp3 or AudioCodec.Flac or AudioCodec.Ac3 or AudioCodec.Eac3)
                    => (1, false),
                (Mkv, _) when AudioCodec.IsMpeg4Audio(codec) => (1, false),
                _ => (0, false)
            };
    }
}
