namespace YoutubeDownloader.Domain.Media
{
    public static class VideoCodec
    {
        public const string H264 = "h264";
        public const string Av1 = "av01";
        public const string Vp8 = "vp8";
        public const string Vp9 = "vp9";
        public const string Hevc = "hvc1";

        public static string? GetFamily(string? codec)
            => codec?.Split('.', 2)[0].ToLowerInvariant() switch
            {
                "avc1" or "avc3" => H264,
                "vp08" => Vp8,
                "vp09" => Vp9,
                "hev1" => Hevc,
                var family => family
            };
    }
}
