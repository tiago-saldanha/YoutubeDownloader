using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YoutubeDownloader.Infrastructure.Configuration;
using YoutubeDownloader.Infrastructure.Interfaces.Ffpmeg;

namespace YoutubeDownloader.Infrastructure.Services.Ffmpeg
{
    public class FfmpegService(IOptions<FfmpegOptions> options, ILogger<FfmpegService> logger) : IFfmpegService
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
            cancellationToken.ThrowIfCancellationRequested();
            using var process = FfmpegCommand.Start(Executable, audioPath, videoPath, outputPath, convertAudio, outputLimit);
            var pid = process.Id;
            logger.LogInformation("FFmpeg {Pid} started writing {OutputPath}", pid, outputPath);

            await Task.WhenAll(
                LogProgressAsync(process.StandardOutput, pid),
                LogErrorsAsync(process.StandardError, pid),
                WaitForExitAsync(process, cancellationToken));

            if (process.ExitCode != 0)
                throw new InvalidOperationException($"FFmpeg {pid} failed (exit code {process.ExitCode}).");

            logger.LogInformation("FFmpeg {Pid} finished successfully", pid);
        }

        private static async Task WaitForExitAsync(Process process, CancellationToken cancellationToken)
        {
            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException) when (process.HasExited)
                {
                    // FFmpeg exited between cancellation and the kill request.
                }

                await process.WaitForExitAsync();
                throw;
            }
        }

        private async Task LogErrorsAsync(StreamReader reader, int pid)
        {
            while (await reader.ReadLineAsync() is { } line)
                logger.LogError("FFmpeg {Pid}: {Diagnostic}", pid, line);
        }

        private async Task LogProgressAsync(StreamReader reader, int pid)
        {
            var interval = Stopwatch.StartNew();
            var mediaTime = "N/A";
            var speed = "N/A";
            while (await reader.ReadLineAsync() is { } line)
            {
                if (line.StartsWith("out_time=", StringComparison.Ordinal))
                    mediaTime = line["out_time=".Length..];
                else if (line.StartsWith("speed=", StringComparison.Ordinal))
                    speed = line["speed=".Length..].Trim();
                else if (line == "progress=end" || (line == "progress=continue" && interval.Elapsed >= TimeSpan.FromSeconds(5)))
                {
                    logger.LogInformation("FFmpeg {Pid} processed {MediaTime} at {Speed}", pid, mediaTime, speed);
                    interval.Restart();
                }
            }
        }
    }
}
