#nullable enable

namespace YoutubeDownloader.Infrastructure.Services
{
    internal sealed class DownloadStorageEntry(DownloadWorkspace workspace, long reservedBytes)
    {
        public DownloadWorkspace Workspace { get; } = workspace;
        public Guid OwnerId { get; set; }
        public string? FilePath { get; set; }
        public string? FileName { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }
        public bool Finished { get; set; }
        public long ReservedBytes { get; set; } = reservedBytes;
        public long FileBytes { get; set; }
        public bool WorkRemoved { get; set; }
        public int Readers { get; set; }
    }
}
