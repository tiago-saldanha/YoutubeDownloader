using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Web;
using YoutubeDownloader.Application.Exceptions;
using YoutubeDownloader.Infrastructure.Helpers;
using YoutubeDownloader.Infrastructure.Interfaces.Youtube;
using YoutubeExplode;
using YoutubeExplode.Videos;
using YoutubeExplode.Videos.Streams;

namespace YoutubeDownloader.Infrastructure.Services.Youtube
{
    public class YoutubeDownloadClient : IYoutubeDownloadClient
    {
        private Lazy<Task<YoutubeClient>> _clientLazy;
        private readonly IMemoryCache _cache;
        private readonly ILogger<YoutubeDownloadClient> _logger;

        public YoutubeDownloadClient(
            IMemoryCache cache,
            ILogger<YoutubeDownloadClient> logger)
        {
            _cache = cache;
            _logger = logger;
            _clientLazy = new Lazy<Task<YoutubeClient>>(CreateClientAsync);
        }

        public async Task<Video> GetVideoAsync(
            string url,
            CancellationToken cancellationToken)
        {
            var key = $"video:{GetVideoId(url)}";
            try
            {
                return await _cache.GetOrCreateAsync(key, async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(60);

                    _logger.LogInformation("Cache MISS (Video) [{url}]", url);

                    return await FetchVideoInternalAsync(url, cancellationToken);
                });
            }
            catch
            {
                _cache.Remove(url);
                throw;
            }
        }

        public async Task<StreamManifest> GetManifestAsync(
            string videoId,
            CancellationToken cancellationToken, bool refresh = false)
        {
            var key = $"manifest:{videoId}";
            if (refresh)
            {
                var manifest = await FetchManifestInternalAsync(videoId, cancellationToken);
                _cache.Set(key, manifest, TimeSpan.FromMinutes(10));
                return manifest;
            }
            try
            {
                return await _cache.GetOrCreateAsync(key, async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);

                    _logger.LogInformation("Cache MISS for video [{videoId}]. Fetching manifest...", videoId);

                    return await FetchManifestInternalAsync(videoId, cancellationToken);
                });
            }
            catch
            {
                _cache.Remove(videoId);
                throw;
            }
        }

        public async Task DownloadStreamAsync(
            IStreamInfo streamInfo,
            string filePath,
            IProgress<double> progress,
            CancellationToken cancellationToken)
        {
            var client = await GetClientAsync(cancellationToken);
            await using var input = await client.Videos.Streams.GetAsync(streamInfo, cancellationToken);
            await using var output = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            var limit = streamInfo.Size.Bytes;
            var buffer = new byte[64 * 1024];
            long bytes = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken)) != 0)
            {
                if (read > limit - bytes)
                    throw new DownloadLimitException("A media stream exceeded its declared size.");

                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                bytes += read;
                progress.Report((double)bytes / limit);
            }

            if (bytes != limit)
                throw new IOException("A media stream ended before its declared size.");
            _logger.LogInformation("Stream download completed successfully. File saved at {FilePath}.", filePath);
        }

        private async Task<Video> FetchVideoInternalAsync(
            string url,
            CancellationToken cancellationToken)
        {
            var client = await GetClientAsync(cancellationToken);
            _logger.LogInformation("Starting video fetch for [{Url}].", url);
            return await client.Videos.GetAsync(url, cancellationToken);
        }

        private async Task<StreamManifest> FetchManifestInternalAsync(
            string videoId,
            CancellationToken cancellationToken)
        {
            var client = await GetClientAsync(cancellationToken);
            var manifest = await client.Videos.Streams.GetManifestAsync(videoId, cancellationToken);

            _logger.LogInformation("Manifest successfully downloaded for video [{videoId}].", videoId);

            return manifest;
        }

        private static string GetVideoId(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("URL cannot be null or empty.", nameof(url));

            var uri = new Uri(url);

            if (uri.Host.Contains("youtu.be"))
            {
                return uri.AbsolutePath.Trim('/');
            }

            var query = HttpUtility.ParseQueryString(uri.Query);
            var videoId = query["v"];

            if (!string.IsNullOrEmpty(videoId))
                return videoId;

            throw new InvalidOperationException("Invalid YouTube URL format.");
        }

        private async Task<YoutubeClient> CreateClientAsync()
        {
            var handler = new HttpClientHandler 
            { 
                CookieContainer = new CookieContainer(), 
                UseCookies = true 
            };

            var httpClient = new HttpClient(handler);
            httpClient.DefaultRequestHeaders.Add("User-Agent", YoutubeDownloaderInfrastructure.UserAgent);

            var requestUri = new Uri(YoutubeDownloaderInfrastructure.YoutubeUrl);
            try
            {
                using var response = await httpClient.GetAsync(requestUri);
                response.EnsureSuccessStatusCode();
                var cookies = handler.CookieContainer.GetCookies(requestUri).ToList().AsReadOnly();
                return new YoutubeClient(httpClient, cookies);
            }
            catch
            {
                httpClient.Dispose();
                throw;
            }
        }

        private Task<YoutubeClient> GetClientAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = Volatile.Read(ref _clientLazy);
            if (current.IsValueCreated && current.Value.IsFaulted)
            {
                var replacement = new Lazy<Task<YoutubeClient>>(CreateClientAsync);
                Interlocked.CompareExchange(ref _clientLazy, replacement, current);
            }

            return Volatile.Read(ref _clientLazy).Value.WaitAsync(cancellationToken);
        }
    }
}