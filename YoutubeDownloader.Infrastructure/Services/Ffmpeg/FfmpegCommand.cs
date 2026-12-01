using System.Diagnostics;
using System.Globalization;

namespace YoutubeDownloader.Infrastructure.Services.Ffmpeg
{
    internal static class FfmpegCommand
    {
        internal static Process Start(
            string executable, string audioPath, string? videoPath, string outputPath, bool convertAudio, long outputLimit)
        {
            if (!File.Exists(executable))
                throw new FileNotFoundException("Configure Ffmpeg:Path or install FFmpeg at the default path.", executable);

            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                ArgumentList = { "-nostdin", "-hide_banner", "-loglevel", "error", "-nostats", "-progress", "pipe:1", "-xerror" }
            };

            List<string> media = ["-i", videoPath ?? audioPath];
            if (videoPath is null)
            {
                media.AddRange(["-map", "0:a:0", "-c:a", "libmp3lame", "-b:a", "192k", "-compression_level:a", "7"]);
            }
            else
            {
                var separateAudio = videoPath != audioPath;
                if (separateAudio)
                    media.AddRange(["-i", audioPath]);

                media.AddRange(["-map", "0:v:0", "-map", separateAudio ? "1:a:0" : "0:a:0",
                    "-c:v", "copy", "-c:a", convertAudio ? "aac" : "copy"]);
            }

            media.AddRange(["-fs", outputLimit.ToString(CultureInfo.InvariantCulture), outputPath]);
            foreach (var argument in media)
                start.ArgumentList.Add(argument);

            return Process.Start(start) ?? throw new InvalidOperationException("FFmpeg did not start.");
        }
    }
}
