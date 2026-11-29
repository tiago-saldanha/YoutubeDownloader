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

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.MapControllers();
app.MapPost("/api/session", (HttpRequest request) => request.HasJsonContentType()
    ? Results.NoContent()
    : Results.StatusCode(StatusCodes.Status415UnsupportedMediaType));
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