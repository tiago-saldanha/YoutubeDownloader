#nullable enable

namespace YoutubeDownloader.Infrastructure.Services
{
    public sealed class DownloadReadLease(FileStream stream, string fileName, Action release) : IDisposable
    {
        private Action? _release = release;
        public FileStream Stream { get; } = stream;
        public string FileName { get; } = fileName;

        public void Dispose()
        {
            var onRelease = Interlocked.Exchange(ref _release, null);
            if (onRelease is null)
                return;

            try { Stream.Dispose(); }
            finally { onRelease(); }
        }
    }
}
