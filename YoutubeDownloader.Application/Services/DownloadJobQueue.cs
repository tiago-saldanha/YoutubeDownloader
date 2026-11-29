#nullable enable

using System.Threading.Channels;
using YoutubeDownloader.Domain.Commands;
using YoutubeDownloader.Domain.ViewModel;

namespace YoutubeDownloader.Application.Services
{
    public sealed class DownloadJobQueue(DownloadJobOptions options, TimeProvider clock)
    {
        private static readonly TimeSpan HistoryRetention = TimeSpan.FromHours(24);
        private readonly Lock _gate = new();
        private readonly Dictionary<Guid, Job> _jobs = [];
        private readonly LinkedList<Job> _pending = [];

        // Only signal that work is available. Pending nodes can be removed on cancellation.
        private readonly Channel<bool> _ready = Channel.CreateBounded<bool>(1);
        private readonly Channel<bool> _changesReady = Channel.CreateBounded<bool>(1);

        // Keep the latest snapshot per job while the publisher is busy.
        private readonly Dictionary<Guid, Change> _changes = [];

        public Admission Enqueue(Guid ownerId, DownloadCommand command, out Snapshot? snapshot)
        {
            snapshot = null;
            if (ownerId == Guid.Empty || !IsValid(command))
                return Admission.Invalid;

            lock (_gate)
            {
                var now = clock.GetUtcNow();
                foreach (var expired in _jobs.Values.Where(job => IsExpired(job, now)).ToArray())
                {
                    _jobs.Remove(expired.Id);
                    _changes.Remove(expired.Id);
                }

                if (_jobs.Values.Count(job => job.OwnerId == ownerId && job.FinishedAt is null) >= options.PerSession)
                    return Admission.SessionLimit;

                if (_pending.Count >= options.QueueCapacity || _jobs.Count >= options.MaxTrackedJobs)
                    return Admission.Full;

                var job = new Job(ownerId, command, now);
                _jobs.Add(job.Id, job);
                job.Node = _pending.AddLast(job);
                _ready.Writer.TryWrite(true);
                snapshot = RecordChange(job);
                return Admission.Accepted;
            }
        }

        public Snapshot? Get(Guid ownerId, Guid id)
        {
            lock (_gate)
                return Find(ownerId, id) is { } job ? ToSnapshot(job) : null;
        }

        public IReadOnlyList<Snapshot> List(Guid ownerId)
        {
            lock (_gate)
            {
                var now = clock.GetUtcNow();
                return _jobs.Values.Where(job => job.OwnerId == ownerId && !IsExpired(job, now))
                    .OrderByDescending(job => job.CreatedAt)
                    .Select(ToSnapshot).ToArray();
            }
        }

        public Snapshot? Cancel(Guid ownerId, Guid id)
        {
            lock (_gate)
            {
                if (Find(ownerId, id) is not { } job)
                    return null;

                if (job.Node is { } node)
                {
                    _pending.Remove(node);
                    job.Node = null;
                    MarkFinished(job, State.Canceled, null);
                    RecordChange(job);
                }
                else if (job.State == State.Running)
                {
                    job.State = State.Canceling;
                    job.CancellationCallbacks = job.Cancellation!.CancelAsync();
                    RecordChange(job);
                }

                return ToSnapshot(job);
            }
        }

        public async ValueTask<Job> TakeAsync(CancellationToken stoppingToken)
        {
            while (await _ready.Reader.WaitToReadAsync(stoppingToken))
            {
                lock (_gate)
                {
                    stoppingToken.ThrowIfCancellationRequested();
                    if (!_ready.Reader.TryRead(out _) || _pending.First is not { } node)
                        continue;

                    _pending.RemoveFirst();
                    var job = node.Value;
                    job.Node = null;
                    job.Cancellation = new CancellationTokenSource();
                    job.State = State.Running;
                    RecordChange(job);
                    if (_pending.Count > 0)
                        _ready.Writer.TryWrite(true);
                    return job;
                }
            }

            throw new InvalidOperationException("The download queue is closed.");
        }

        public void Report(Job job, double progress)
        {
            if (!double.IsFinite(progress))
                return;

            var percent = (int)(Math.Clamp(progress, 0, 1) * 99);
            lock (_gate)
            {
                if (job.State != State.Running || percent <= job.Progress)
                    return;

                job.Progress = percent;
                RecordChange(job);
            }
        }

        public Completion Complete(Job job, DownloadFileViewModel? result, string? error, bool stopping)
        {
            lock (_gate)
            {
                var canceled = job.State == State.Canceling || stopping;
                var succeeded = !canceled && result.HasValue && error is null;
                if (succeeded)
                {
                    job.Result = result;
                    job.Progress = 100;
                }
                MarkFinished(job, canceled ? State.Canceled : succeeded ? State.Succeeded : State.Failed,
                    canceled ? null : error);
                RecordChange(job);
                var callbacks = job.CancellationCallbacks;
                job.Cancellation = null;
                job.CancellationCallbacks = Task.CompletedTask;
                return new Completion(succeeded, callbacks);
            }
        }

        public async ValueTask<IReadOnlyList<Change>> TakeChangesAsync(CancellationToken cancellationToken)
        {
            await _changesReady.Reader.ReadAsync(cancellationToken);
            lock (_gate)
            {
                var batch = _changes.Values.ToArray();
                _changes.Clear();
                return batch;
            }
        }

        private Snapshot RecordChange(Job job)
        {
            job.Revision++;
            var snapshot = ToSnapshot(job);
            _changes[job.Id] = new Change(job.OwnerId, snapshot);
            _changesReady.Writer.TryWrite(true);
            return snapshot;
        }

        private void MarkFinished(Job job, State state, string? error)
        {
            job.State = state;
            job.Error = error;
            job.FinishedAt = clock.GetUtcNow();
        }

        private Job? Find(Guid ownerId, Guid id)
            => _jobs.TryGetValue(id, out var job) && job.OwnerId == ownerId && !IsExpired(job, clock.GetUtcNow())
                ? job : null;

        private static bool IsExpired(Job job, DateTimeOffset now)
            => job.FinishedAt is { } finishedAt && now - finishedAt >= HistoryRetention;

        private static Snapshot ToSnapshot(Job job)
            => new(job.Id, job.Command.VideoId, job.Command.Format, job.Command.Height, job.State,
                job.Progress, job.CreatedAt, job.FinishedAt, job.Result?.Id, job.Result?.ExpiresAt, job.Result?.Title, job.Error, job.Revision);

        private static bool IsValid(DownloadCommand command)
            => command.VideoId is { Length: 11 } && command.VideoId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') &&
                (command.Format == "mp3" ? command.Height is null :
                    command.Format is "mp4" or "webm" or "mkv" && command.Height is > 0);

        public enum Admission { Accepted, Invalid, SessionLimit, Full }
        public enum State { Queued, Running, Canceling, Succeeded, Failed, Canceled }

        public sealed record Snapshot(Guid Id, string VideoId, string Format, int? Height, State State, int Progress,
            DateTimeOffset CreatedAt, DateTimeOffset? FinishedAt, Guid? DownloadId, DateTimeOffset? DownloadExpiresAt, string? Title, string? Error, long Revision);

        public sealed record Change(Guid OwnerId, Snapshot Snapshot);

        public sealed record Completion(bool KeepDownload, Task CancellationCallbacks);

        public sealed class Job(Guid ownerId, DownloadCommand command, DateTimeOffset createdAt)
        {
            public Guid Id { get; } = Guid.NewGuid();
            public Guid OwnerId { get; } = ownerId;
            public DownloadCommand Command { get; } = command;
            public CancellationTokenSource? Cancellation { get; internal set; }
            internal DateTimeOffset CreatedAt { get; } = createdAt;
            internal LinkedListNode<Job>? Node { get; set; }
            internal Task CancellationCallbacks { get; set; } = Task.CompletedTask;
            internal State State { get; set; }
            internal int Progress { get; set; }
            internal long Revision { get; set; }
            internal DateTimeOffset? FinishedAt { get; set; }
            internal DownloadFileViewModel? Result { get; set; }
            internal string? Error { get; set; }
        }
    }
}
