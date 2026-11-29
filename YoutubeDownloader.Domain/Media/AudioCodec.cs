namespace YoutubeDownloader.Domain.Media
{
    public static class AudioCodec
    {
        public const string Aac = "aac";
        public const string Opus = "opus";
        public const string Vorbis = "vorbis";
        public const string Mp3 = "mp3";
        public const string Flac = "flac";
        public const string Ac3 = "ac-3";
        public const string Eac3 = "ec-3";

        private const string AacLc = "mp4a.40.2";
        private const string Mpeg4AudioPrefix = "mp4a.";

        public static string? Normalize(string? codec)
            => string.Equals(codec, AacLc, StringComparison.OrdinalIgnoreCase) ? Aac : codec?.ToLowerInvariant();

        public static bool IsMpeg4Audio(string? codec)
            => codec?.StartsWith(Mpeg4AudioPrefix, StringComparison.OrdinalIgnoreCase) == true;
    }
}
