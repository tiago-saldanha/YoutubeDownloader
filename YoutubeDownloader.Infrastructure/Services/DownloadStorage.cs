#nullable enable

using Microsoft.Extensions.Logging;
using YoutubeDownloader.Domain.ViewModel;

namespace YoutubeDownloader.Infrastructure.Services
{
    public sealed class DownloadStorage(string root, TimeProvider clock, ILogger<DownloadStorage> logger)
    {
        private static readonly TimeSpan Retention = TimeSpan.FromMinutes(15);
        private readonly Lock _gate = new();
        private readonly Dictionary<Guid, Entry> _entries = [];

        public Workspace CreateWorkspace()
        {
            lock (_gate)
            {
                var id = Guid.NewGuid();
                var workPath = Path.Combine(GetDirectory(id), "work");
                var workspace = new Workspace(id, workPath);
                Directory.CreateDirectory(workPath);
                _entries.Add(id, new Entry(workspace));
                return workspace;
            }
        }

        public DownloadFileViewModel Publish(Workspace workspace, Guid ownerId, string format, string fileName)
        {
            lock (_gate)
            {
                var entry = _entries[workspace.Id];
                if (entry.Finished || entry.FilePath is not null || ownerId == Guid.Empty)
                    throw new InvalidOperationException("Cannot publish this download.");

                var name = $"result.{format}";
                var filePath = Path.Combine(GetDirectory(workspace.Id), name);
                File.Move(Path.Combine(workspace.Path, name), filePath);
                entry.OwnerId = ownerId;
                entry.FilePath = filePath;
                entry.FileName = fileName;
                entry.ExpiresAt = clock.GetUtcNow() + Retention;
                return new DownloadFileViewModel(workspace.Id);
            }
        }

        public void Finish(Workspace workspace)
        {
            lock (_gate)
            {
                var entry = _entries[workspace.Id];
                entry.Finished = true;
                CleanEntry(workspace.Id, entry);
            }
        }

        public ReadLease? TryOpen(Guid id, Guid ownerId)
        {
            lock (_gate)
            {
                if (!_entries.TryGetValue(id, out var entry) || entry.OwnerId != ownerId ||
                    entry.FilePath is not { } path || entry.ExpiresAt <= clock.GetUtcNow())
                    return null;

                try
                {
                    var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                        bufferSize: 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    entry.Readers++;
                    return new ReadLease(stream, entry.FileName!, () => Release(entry));
                }
                catch (FileNotFoundException)
                {
                    return null;
                }
                catch (DirectoryNotFoundException)
                {
                    return null;
                }
            }
        }

        public void Sweep()
        {
            lock (_gate)
            {
                Directory.CreateDirectory(root);
                foreach (var directory in Directory.EnumerateDirectories(root))
                {
                    if (!Guid.TryParseExact(Path.GetFileName(directory), "N", out var id))
                        continue;

                    if (_entries.TryGetValue(id, out var entry))
                        CleanEntry(id, entry);
                    else
                        TryDeleteDirectory(directory);
                }

                foreach (var (id, entry) in _entries.ToArray())
                {
                    if (entry.Finished && entry.Readers == 0 && !Directory.Exists(GetDirectory(id)))
                        _entries.Remove(id);
                }
            }
        }

        private void Release(Entry entry)
        {
            lock (_gate)
                entry.Readers--;
        }

        private void CleanEntry(Guid id, Entry entry)
        {
            if (!entry.Finished)
                return;

            if (entry.Readers == 0 && (entry.FilePath is null || entry.ExpiresAt <= clock.GetUtcNow()))
            {
                if (TryDeleteDirectory(GetDirectory(id)))
                    _entries.Remove(id);
                return;
            }

            if (!entry.WorkRemoved)
                entry.WorkRemoved = TryDeleteDirectory(entry.Workspace.Path);
        }

        private string GetDirectory(Guid id) => Path.Combine(root, id.ToString("N"));

        private bool TryDeleteDirectory(string path)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return true;
            }
            catch (DirectoryNotFoundException)
            {
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Could not clean download directory {Directory}. Will retry.", path);
                return false;
            }
        }

        public sealed record Workspace(Guid Id, string Path);

        public sealed class ReadLease(FileStream stream, string fileName, Action release) : IDisposable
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

        private sealed class Entry(Workspace workspace)
        {
            public Workspace Workspace { get; } = workspace;
            public Guid OwnerId { get; set; }
            public string? FilePath { get; set; }
            public string? FileName { get; set; }
            public DateTimeOffset ExpiresAt { get; set; }
            public bool Finished { get; set; }
            public bool WorkRemoved { get; set; }
            public int Readers { get; set; }
        }
    }
}
