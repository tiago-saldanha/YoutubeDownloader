using Microsoft.Extensions.Logging;
using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Domain.Commands;
using YoutubeDownloader.Domain.ViewModel;

namespace YoutubeDownloader.Application.Services
{
    public class YoutubeAppService(
        IYoutubeService youtubeService, 
        ILogger<YoutubeAppService> logger) : IYoutubeAppService
    {
        public async Task<StreamManifestViewModel> DownloadManifestAsync(
            DownloadManifestCommand command, 
            CancellationToken cancellationToken)
        {
            logger.LogInformation("Starting manifest download for video [{Url}].", command.Url);
            return await youtubeService.DownloadManifestAsync(command, cancellationToken);
        }

        public async Task<DownloadFileViewModel> DownloadFileAsync(
            DownloadCommand command,
            Guid ownerId,
            IProgress<double> progress, 
            CancellationToken cancellationToken)
        {
            logger.LogInformation(
                "Starting {Format} download for video [{VideoId}].",
                command.Format,
                command.VideoId);
            return await youtubeService.DownloadFileAsync(command, ownerId, progress, cancellationToken);
        }
    }
}
