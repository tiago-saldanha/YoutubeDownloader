using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using MudBlazor.Services;
using YoutubeDownloader.Web.Components;
using YoutubeDownloader.Web.Extensions;
using YoutubeDownloader.Web.Middlewares;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseStaticWebAssets();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder
    .ConfigureWeb()
    .ConfigureCache()
    .ConfigureApplication()
    .ConfigureInfrastructure();

builder.Services.AddMudServices();
builder.Services.AddProblemDetails();

var reverseProxy = builder.Configuration["ReverseProxy:Address"];
if (!string.IsNullOrWhiteSpace(reverseProxy))
{
    if (!IPAddress.TryParse(reverseProxy, out var address))
        throw new InvalidOperationException("ReverseProxy:Address must be an IP address.");

    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        options.KnownProxies.Add(address);
    });
}

var keyDirectory = builder.Configuration["DataProtection:KeyDirectory"];
if (!string.IsNullOrWhiteSpace(keyDirectory))
{
    var path = Path.GetFullPath(keyDirectory, builder.Environment.ContentRootPath);
    builder.Services.AddDataProtection()
        .SetApplicationName("YoutubeDownloader")
        .PersistKeysToFileSystem(Directory.CreateDirectory(path));
}

var app = builder.Build();

if (!string.IsNullOrWhiteSpace(reverseProxy))
    app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.MapControllers();
app.MapGet("/healthz", () => Results.NoContent());
app.MapPost("/api/session", (HttpRequest request) => request.HasJsonContentType()
    ? Results.NoContent()
    : Results.StatusCode(StatusCodes.Status415UnsupportedMediaType));
if (string.IsNullOrWhiteSpace(reverseProxy))
    app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<AnonymousSessionMiddleware>();
app.Use(async (context, next) =>
{
    var staticPath = new PathString(context.Request.Path.Value?.Replace('\\', '/'));
    if (staticPath.StartsWithSegments("/downloads"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next(context);
});
app.UseStaticFiles();
app.UseAntiforgery();
app.MapDownloadJobUpdates();

var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
var clientEntry = Path.Combine(webRoot, "client", "index.html");
if (File.Exists(clientEntry))
{
    app.MapGet("/", () => Results.File(clientEntry, "text/html; charset=utf-8"));
}
else
{
    app.MapRazorComponents<App>()
        .AddInteractiveServerRenderMode()
        .AddAdditionalAssemblies(typeof(YoutubeDownloader.SharedUI.Components.Pages.Home).Assembly);
}

app.Run();