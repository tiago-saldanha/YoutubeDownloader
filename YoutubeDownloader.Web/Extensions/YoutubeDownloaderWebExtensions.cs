using Microsoft.AspNetCore.Authentication.Cookies;
using YoutubeDownloader.Infrastructure.Services;
using MudBlazor;
using MudBlazor.Services;
using YoutubeDownloader.Web.Services;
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
            builder.Services.AddControllers();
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

            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddSingleton(services => new DownloadStorage(root,
                services.GetRequiredService<TimeProvider>(), services.GetRequiredService<ILogger<DownloadStorage>>()));
            builder.Services.AddHostedService<FileCleanupWorker>();
            builder.Services.Configure<FfmpegOptions>(builder.Configuration.GetSection("Ffmpeg"));
            return builder;
        }

        private static bool IsWithin(string directory, string path)
        {
            var relative = Path.GetRelativePath(directory, path);
            return !Path.IsPathRooted(relative) && relative != ".." &&
                !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
        }
    }
}
