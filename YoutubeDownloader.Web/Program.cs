using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using YoutubeDownloader.Web.Extensions;
using YoutubeDownloader.Web.Middlewares;

var builder = WebApplication.CreateBuilder(args);

builder
    .ConfigureWeb()
    .ConfigureCache()
    .ConfigureApplication()
    .ConfigureInfrastructure();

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
app.MapDownloadJobUpdates();

var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
var clientEntry = Path.Combine(webRoot, "client", "index.html");
app.MapGet("/", () => File.Exists(clientEntry)
    ? Results.File(clientEntry, "text/html; charset=utf-8")
    : Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
        title: "The React frontend has not been built. Run the frontend build or use the Vite development server."));

app.Run();