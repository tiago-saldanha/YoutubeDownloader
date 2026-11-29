namespace YoutubeDownloader.Infrastructure.Interfaces.Ffpmeg
{
    public interface IFfmpegService
    {
        bool SupportsAv1 { get; }

        Task WriteAsync(
            string audioPath, string? videoPath, string outputPath, bool convertAudio, long outputLimit, CancellationToken cancellationToken);
    }
}
