namespace YoutubeDownloader.Infrastructure.Services.Youtube
{
    internal sealed class StreamDownloadProgress(IProgress<double> progress, double offset, double scale) : IProgress<double>
    {
        public void Report(double value) => progress.Report(offset + Math.Clamp(value, 0, 1) * scale);
    }
}
