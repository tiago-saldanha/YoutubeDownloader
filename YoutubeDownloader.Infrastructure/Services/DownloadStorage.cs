#nullable enable

using Microsoft.Extensions.Logging;
using YoutubeDownloader.Application.Exceptions;
using YoutubeDownloader.Infrastructure.Configuration;
using YoutubeDownloader.Domain.ViewModel;

namespace YoutubeDownloader.Infrastructure.Services
{
    public sealed class DownloadStorage(string root, DownloadStorageOptions options, TimeProvider clock, ILogger<DownloadStorage> logger)
    {
        private static readonly TimeSpan Retention = TimeSpan.FromMinutes(15);
        private readonly Lock _gate = new();
        private readonly Dictionary<Guid, DownloadStorageEntry> _entries = [];

        public bool CanFitInput(long inputBytes) => inputBytes > 0 && inputBytes < options.MaxJobBytes;

        public DownloadWorkspace CreateWorkspace(long inputBytes)
        {
            lock (_gate)
            {
                if (!CanFitInput(inputBytes))
                    throw new DownloadLimitException(DownloadLimitReason.JobStorageLimit, "The selected media exceeds the per-job storage limit.");

                Directory.CreateDirectory(root);
                var usedBudget = _entries.Values.Sum(entry => entry.ReservedBytes);
                var activeBudget = _entries.Values.Where(entry => !entry.WorkRemoved)
                    .Sum(entry => entry.ReservedBytes);
                var volume = new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(root)! : root);
                if (options.MaxJobBytes > options.MaxStorageBytes - usedBudget ||
                    options.MaxJobBytes > volume.AvailableFreeSpace - options.MinFreeBytes - activeBudget)
                    throw new DownloadLimitException(DownloadLimitReason.ServerStorageUnavailable, "There is not enough storage available for this download.");

                var id = Guid.NewGuid();
                var workPath = Path.Combine(GetDirectory(id), "work");
                var workspace = new DownloadWorkspace(id, workPath, options.MaxJobBytes - inputBytes);
                Directory.CreateDirectory(workPath);
                _entries.Add(id, new DownloadStorageEntry(workspace, options.MaxJobBytes));
                return workspace;
            }
        }

        public DownloadFileViewModel Publish(DownloadWorkspace workspace, Guid ownerId, string format, string fileName)
        {
            lock (_gate)
            {
                var entry = _entries[workspace.Id];
                if (entry.Finished || entry.FilePath is not null || ownerId == Guid.Empty)
                    throw new InvalidOperationException("Cannot publish this download.");

                var name = $"result.{format}";
                var filePath = Path.Combine(GetDirectory(workspace.Id), name);
                var stagedFile = Path.Combine(workspace.Path, name);
                var bytes = new FileInfo(stagedFile).Length;
                if (bytes >= workspace.OutputLimit)
                    throw new DownloadLimitException(DownloadLimitReason.JobStorageLimit, "The output exceeds the per-job storage limit.");
                if (bytes == 0)
                    throw new IOException("FFmpeg produced an empty file.");

                File.Move(stagedFile, filePath);
                entry.FileBytes = bytes;
                entry.OwnerId = ownerId;
                entry.FilePath = filePath;
                entry.FileName = fileName;
                entry.ExpiresAt = clock.GetUtcNow() + Retention;
                return new DownloadFileViewModel(workspace.Id, entry.ExpiresAt);
            }
        }

        public void Finish(DownloadWorkspace workspace)
        {
            lock (_gate)
            {
                var entry = _entries[workspace.Id];
                entry.Finished = true;
                CleanEntry(workspace.Id, entry);
            }
        }

        public void Discard(Guid id)
        {
            lock (_gate)
            {
                if (_entries.TryGetValue(id, out var entry))
                {
                    entry.ExpiresAt = clock.GetUtcNow();
                    CleanEntry(id, entry);
                }
            }
        }

        public DownloadReadLease? TryOpen(Guid id, Guid ownerId)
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
                    return new DownloadReadLease(stream, entry.FileName!, () => Release(entry));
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

        private void Release(DownloadStorageEntry entry)
        {
            lock (_gate)
                entry.Readers--;
        }

        private void CleanEntry(Guid id, DownloadStorageEntry entry)
        {
            if (!entry.Finished)
                return;

            if (entry.Readers == 0 && (entry.FilePath is null || entry.ExpiresAt <= clock.GetUtcNow()))
            {
                if (TryDeleteDirectory(GetDirectory(id)))
                    _entries.Remove(id);
                return;
            }

            if (!entry.WorkRemoved && TryDeleteDirectory(entry.Workspace.Path))
            {
                entry.WorkRemoved = true;
                entry.ReservedBytes = entry.FileBytes;
            }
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
    }
}
