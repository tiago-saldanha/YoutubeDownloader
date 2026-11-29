#nullable enable

using YoutubeDownloader.Domain.Commands;
using YoutubeDownloader.Domain.ViewModel;

namespace YoutubeDownloader.Application.Services
{
    public sealed class DownloadJob(Guid ownerId, DownloadCommand command, DateTimeOffset createdAt)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public Guid OwnerId { get; } = ownerId;
        public DownloadCommand Command { get; } = command;
        public CancellationTokenSource? Cancellation { get; internal set; }
        internal DateTimeOffset CreatedAt { get; } = createdAt;
        internal LinkedListNode<DownloadJob>? Node { get; set; }
        internal Task CancellationCallbacks { get; set; } = Task.CompletedTask;
        internal DownloadJobState State { get; set; }
        internal int Progress { get; set; }
        internal long Revision { get; set; }
        internal DateTimeOffset? FinishedAt { get; set; }
        internal DownloadFileViewModel? Result { get; set; }
        internal string? Error { get; set; }
    }
}
