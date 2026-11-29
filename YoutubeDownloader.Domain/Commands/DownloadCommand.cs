namespace YoutubeDownloader.Domain.Commands
{
    public readonly record struct DownloadCommand(string VideoId, string Format, int? Height);
}
