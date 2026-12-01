namespace YoutubeDownloader.Infrastructure.Configuration
{
    public sealed class DownloadStorageOptions
    {
        public const long MiB = 1024 * 1024;
        public long MaxJobBytes { get; init; } = 4096 * MiB;
        public long MaxStorageBytes { get; init; } = 12288 * MiB;
        public long MinFreeBytes { get; init; } = 256 * MiB;
    }
}
