using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Options;
using YoutubeDownloader.Infrastructure.Configuration;
using YoutubeDownloader.Infrastructure.Interfaces.Ffpmeg;

namespace YoutubeDownloader.Infrastructure.Services.Ffmpeg
{
    public class FfmpegService(IOptions<FfmpegOptions> options) : IFfmpegService
    {
        private static readonly string BundledWindowsPath =
            Path.GetFullPath(Path.Combine("lib", "ffmpeg.exe"), AppContext.BaseDirectory);

        public bool SupportsAv1 => !OperatingSystem.IsWindows() ||
            !string.Equals(Executable, BundledWindowsPath, StringComparison.OrdinalIgnoreCase);

        private string Executable => string.IsNullOrWhiteSpace(options.Value.Path)
            ? OperatingSystem.IsWindows() ? BundledWindowsPath : "/usr/bin/ffmpeg"
            : Path.GetFullPath(options.Value.Path, AppContext.BaseDirectory);

        public async Task WriteAsync(
            string audioPath, string? videoPath, string outputPath, bool convertAudio, long outputLimit, CancellationToken cancellationToken)
        {
            var executable = Executable;
            if (!File.Exists(executable))
                throw new FileNotFoundException("Configure Ffmpeg:Path or install FFmpeg at the default path.", executable);

            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            string[] arguments = videoPath switch
            {
                null => ["-i", audioPath, "-map", "0:a:0", "-c:a", "libmp3lame", "-b:a", "192k"],
                _ when videoPath == audioPath => ["-i", videoPath, "-map", "0:v:0", "-map", "0:a:0", "-c:v", "copy", "-c:a", convertAudio ? "aac" : "copy"],
                _ => ["-i", videoPath, "-i", audioPath, "-map", "0:v:0", "-map", "1:a:0", "-c:v", "copy", "-c:a", convertAudio ? "aac" : "copy"]
            };
            foreach (var argument in new[] { "-nostdin", "-hide_banner", "-loglevel", "error", "-xerror" }
                .Concat(arguments).Concat(["-fs", outputLimit.ToString(CultureInfo.InvariantCulture), outputPath]))
                start.ArgumentList.Add(argument);

            cancellationToken.ThrowIfCancellationRequested();
            using var process = Process.Start(start) ?? throw new InvalidOperationException("FFmpeg did not start.");
            var errorOutput = process.StandardError.ReadToEndAsync();
            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    try { process.Kill(entireProcessTree: true); }
                    catch (InvalidOperationException) when (process.HasExited) { }
                }

                await process.WaitForExitAsync();
                await errorOutput;
                throw;
            }

            var error = await errorOutput;
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"FFmpeg failed (exit code {process.ExitCode}): {error.Trim()}");
        }
    }
}
