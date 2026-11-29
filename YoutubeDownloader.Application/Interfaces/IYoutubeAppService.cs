using YoutubeDownloader.Domain.Commands;
using YoutubeDownloader.Domain.ViewModel;

namespace YoutubeDownloader.Application.Interfaces
{
    public interface IYoutubeAppService
    {
        Task<StreamManifestViewModel> DownloadManifestAsync(DownloadManifestCommand command, CancellationToken cancellationToken);
        Task<DownloadFileViewModel> DownloadFileAsync(DownloadCommand command, Guid ownerId, IProgress<double> progress, CancellationToken cancellationToken);
    }
}
