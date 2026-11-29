namespace YoutubeDownloader.Domain.ViewModel
{
    public record struct StreamInfoViewModel
    {
        public string ContainerName { get; init; }
        public double Size { get; init; }
        public bool IsAudioOnly { get; init; }
        public string AudioCodec { get; init; }
        public string Resolution { get; init; }
        public string VideoCodec { get; init; }
    }
}
