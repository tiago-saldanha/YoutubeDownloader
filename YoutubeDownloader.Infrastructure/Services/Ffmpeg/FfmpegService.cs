using System.Diagnostics;
using System.Globalization;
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
            var executable = Executable;
            if (!File.Exists(executable))
                throw new FileNotFoundException("Configure Ffmpeg:Path or install FFmpeg at the default path.", executable);

            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            string[] arguments = videoPath switch
            {
                null => ["-i", audioPath, "-map", "0:a:0", "-c:a", "libmp3lame", "-b:a", "192k", "-compression_level:a", "7"],
                _ when videoPath == audioPath => ["-i", videoPath, "-map", "0:v:0", "-map", "0:a:0", "-c:v", "copy", "-c:a", convertAudio ? "aac" : "copy"],
                _ => ["-i", videoPath, "-i", audioPath, "-map", "0:v:0", "-map", "1:a:0", "-c:v", "copy", "-c:a", convertAudio ? "aac" : "copy"]
            };
            foreach (var argument in new[] { "-nostdin", "-hide_banner", "-loglevel", "error", "-nostats", "-progress", "pipe:1", "-xerror" }
                .Concat(arguments).Concat(["-fs", outputLimit.ToString(CultureInfo.InvariantCulture), outputPath]))
                start.ArgumentList.Add(argument);

            cancellationToken.ThrowIfCancellationRequested();
            using var process = Process.Start(start) ?? throw new InvalidOperationException("FFmpeg did not start.");
            var pid = process.Id;
            logger.LogInformation("FFmpeg {Pid} started writing {OutputPath}", pid, outputPath);
            var output = Task.WhenAll(LogProgressAsync(process.StandardOutput, pid), LogErrorsAsync(process.StandardError, pid));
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
                await output;
                throw;
            }

            await output;
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"FFmpeg {pid} failed (exit code {process.ExitCode}).");
            logger.LogInformation("FFmpeg {Pid} finished successfully", pid);
        }

        private async Task LogErrorsAsync(StreamReader reader, int pid)
        {
            while (await reader.ReadLineAsync() is { } line)
                logger.LogError("FFmpeg {Pid}: {Diagnostic}", pid, line);
        }

        private async Task LogProgressAsync(StreamReader reader, int pid)
        {
            var interval = Stopwatch.StartNew();
            string mediaTime = "N/A", speed = "N/A";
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
