using YoutubeDownloader.Application.Exceptions;
using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Application.Services;
using YoutubeDownloader.Domain.ViewModel;
using YoutubeDownloader.Infrastructure.Services;

namespace YoutubeDownloader.Web.Services
{
    public sealed class DownloadJobWorker(
        DownloadJobQueue queue,
        DownloadJobOptions options,
        IServiceScopeFactory scopes,
        DownloadStorage storage,
        ILogger<DownloadJobWorker> logger) : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken)
            => Task.WhenAll(Enumerable.Range(0, options.Workers).Select(_ => ConsumeAsync(stoppingToken)));

        private async Task ConsumeAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                DownloadJobQueue.Job job;
                try { job = await queue.TakeAsync(stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }

                await RunAsync(job, stoppingToken);
            }
        }

        private async Task RunAsync(DownloadJobQueue.Job job, CancellationToken stoppingToken)
        {
            using var cancellation = job.Cancellation!;
            using var execution = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token, stoppingToken);
            execution.CancelAfter(options.ExecutionTimeout);
            DownloadFileViewModel? result = null;
            string? error = null;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var youtube = scope.ServiceProvider.GetRequiredService<IYoutubeAppService>();
                result = await youtube.DownloadFileAsync(job.Command, job.OwnerId,
                    new JobProgress(queue, job), execution.Token);
                execution.Token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException) when (execution.IsCancellationRequested)
            {
                error = "The download exceeded the execution time limit.";
            }
            catch (DownloadLimitException ex)
            {
                error = ex.Message;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Download job {JobId} failed.", job.Id);
                error = "The download failed. Try again.";
            }

            var completion = queue.Complete(job, result, error, stoppingToken.IsCancellationRequested);
            if (!completion.KeepDownload && result is { } abandoned)
                storage.Discard(abandoned.Id);

            try { await completion.CancellationCallbacks; }
            catch (Exception ex) { logger.LogWarning(ex, "Cancellation callback failed for job {JobId}.", job.Id); }
        }

        private sealed class JobProgress(DownloadJobQueue queue, DownloadJobQueue.Job job) : IProgress<double>
        {
            public void Report(double value) => queue.Report(job, value);
        }
    }
}
