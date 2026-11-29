#nullable enable

namespace YoutubeDownloader.Infrastructure.Interfaces.Ffpmeg
{
    public interface IFfmpegService
    {
        Task WriteAsync(
            string audioPath, string? videoPath, string outputPath, bool convertAudio, long outputLimit, CancellationToken cancellationToken);
    }
}
