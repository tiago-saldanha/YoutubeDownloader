using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using YoutubeDownloader.Infrastructure.Services;
using MudBlazor;
using MudBlazor.Services;
using YoutubeDownloader.Web.Services;
using YoutubeDownloader.Web.Hubs;
using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Application.Services;
using YoutubeDownloader.Infrastructure.Configuration;
using YoutubeDownloader.Infrastructure.Interfaces.Ffpmeg;
using YoutubeDownloader.Infrastructure.Interfaces.Youtube;
using YoutubeDownloader.Infrastructure.Services.Ffmpeg;
using YoutubeDownloader.Infrastructure.Services.Workers;
using YoutubeDownloader.Infrastructure.Services.Youtube;
using YoutubeDownloader.SharedUI.Interfaces;

namespace YoutubeDownloader.Web.Extensions
{
    public static class YoutubeDownloaderWebExtensions
    {
        public static WebApplicationBuilder ConfigureWeb(this WebApplicationBuilder builder)
        {
            builder.Services.AddControllers().AddJsonOptions(options =>
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
            builder.Services.AddSignalR().AddJsonProtocol(options =>
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
            builder.Services.AddAuthorization();
            builder.Services.AddSingleton<IAppInfoService, WebAppInfoService>();
            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.Cookie.Name = "YoutubeDownloader.Session";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                        ? CookieSecurePolicy.SameAsRequest
                        : CookieSecurePolicy.Always;
                    options.ExpireTimeSpan = TimeSpan.FromHours(24);
                    options.SlidingExpiration = false;
                });
            builder.Services.AddCascadingAuthenticationState();
            builder.Services.AddMudServices(config =>
            {
                config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight;

                config.SnackbarConfiguration.PreventDuplicates = true;
                config.SnackbarConfiguration.NewestOnTop = true;
                config.SnackbarConfiguration.ShowCloseIcon = true;
                config.SnackbarConfiguration.VisibleStateDuration = 2000;
            });
            return builder;
        }

        public static WebApplicationBuilder ConfigureCache(this WebApplicationBuilder builder)
        {
            builder.Services.AddMemoryCache();
            return builder;
        }

        public static WebApplicationBuilder ConfigureApplication(this WebApplicationBuilder builder)
        {
            builder.Services.AddSingleton<IYoutubeDownloadClient, YoutubeDownloadClient>();
            builder.Services.AddScoped<IYoutubeAppService, YoutubeAppService>();
            builder.Services.AddScoped<IYoutubeService, YoutubeService>();
            builder.Services.AddSingleton<IFfmpegService, FfmpegService>();
            return builder;
        }

        public static WebApplicationBuilder ConfigureInfrastructure(this WebApplicationBuilder builder)
        {
            var contentRoot = builder.Environment.ContentRootPath;
            var root = Path.GetFullPath(builder.Configuration["Downloads:Root"] ?? "App_Data/downloads", contentRoot);
            var webRoot = builder.Environment.WebRootPath ?? Path.Combine(contentRoot, "wwwroot");
            if (IsWithin(webRoot, root) || IsWithin(root, webRoot))
                throw new InvalidOperationException("Downloads:Root must be separate from the web root.");

            var jobs = builder.Configuration.GetSection("Jobs").Get<DownloadJobOptions>() ?? new();
            if (jobs.QueueCapacity is < 1 or > 512 || jobs.Workers is < 1 or > 16 ||
                jobs.PerSession < 1 || jobs.MaxTrackedJobs < jobs.QueueCapacity + jobs.Workers ||
                jobs.MaxTrackedJobs > 20_000 ||
                jobs.ExecutionTimeout <= TimeSpan.Zero || jobs.ExecutionTimeout > TimeSpan.FromHours(1))
                throw new InvalidOperationException("Invalid Jobs configuration.");

            var storage = builder.Configuration.GetSection("Downloads").Get<DownloadStorageOptions>() ?? new();
            if (storage.MaxJobBytes <= 1 || storage.MaxStorageBytes < storage.MaxJobBytes ||
                storage.MaxStorageBytes > 1024 * 1024 * DownloadStorageOptions.MiB ||
                storage.MinFreeBytes < 0 || storage.MinFreeBytes > 1024 * 1024 * DownloadStorageOptions.MiB)
                throw new InvalidOperationException("Invalid Downloads storage limits.");

            builder.Services.AddSingleton(jobs);
            builder.Services.AddSingleton<DownloadJobQueue>();
            builder.Services.AddHostedService<DownloadJobWorker>();
            builder.Services.AddHostedService<DownloadJobUpdates>();
            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddSingleton(services => new DownloadStorage(root, storage,
                services.GetRequiredService<TimeProvider>(), services.GetRequiredService<ILogger<DownloadStorage>>()));
            builder.Services.AddHostedService<FileCleanupWorker>();
            builder.Services.Configure<FfmpegOptions>(builder.Configuration.GetSection("Ffmpeg"));
            return builder;
        }

        public static void MapDownloadJobUpdates(this WebApplication app)
        {
            const string hubPath = "/hubs/jobs";
            app.Use(async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments(hubPath) &&
                    context.Request.Headers.TryGetValue("Origin", out var origin) &&
                    !IsSameOrigin(context.Request, origin.ToString()))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }

                await next(context);
            });
            app.MapHub<DownloadJobsHub>(hubPath, options => options.CloseOnAuthenticationExpiration = true)
                .RequireAuthorization();
        }

        private static bool IsSameOrigin(HttpRequest request, string origin)
            => Uri.TryCreate(origin, UriKind.Absolute, out var supplied) &&
                Uri.TryCreate($"{request.Scheme}://{request.Host.ToUriComponent()}", UriKind.Absolute, out var expected) &&
                Uri.Compare(supplied, expected, UriComponents.SchemeAndServer, UriFormat.SafeUnescaped,
                    StringComparison.OrdinalIgnoreCase) == 0;

        private static bool IsWithin(string directory, string path)
        {
            var relative = Path.GetRelativePath(directory, path);
            return !Path.IsPathRooted(relative) && relative != ".." &&
                !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
        }
    }
}
