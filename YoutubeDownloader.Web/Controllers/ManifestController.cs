using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Domain.Commands;

namespace YoutubeDownloader.Web.Controllers
{
    [ApiController]
    [Route("api/manifest")]
    public sealed class ManifestController(IYoutubeAppService youtube, ILogger<ManifestController> logger) : ControllerBase
    {
        [HttpPost]
        [Consumes("application/json")]
        [RequestSizeLimit(4096)]
        public async Task<IActionResult> Find(ManifestRequest request, CancellationToken cancellationToken)
        {
            Response.Headers.CacheControl = "private, no-store";
            if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out _))
                return Unauthorized();

            if (request.Url is not { Length: > 0 and <= 2048 } ||
                !Uri.TryCreate(request.Url.Trim(), UriKind.Absolute, out var url) ||
                url.Scheme is not ("https" or "http") || !url.IsDefaultPort || url.UserInfo.Length != 0 ||
                url.Host is not ("youtube.com" or "www.youtube.com" or "m.youtube.com" or "youtu.be"))
                return InvalidVideoUrl();

            try
            {
                return Ok(await youtube.DownloadManifestAsync(new DownloadManifestCommand(url.AbsoluteUri), cancellationToken));
            }
            catch (ArgumentException)
            {
                return InvalidVideoUrl();
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Could not retrieve the requested YouTube manifest.");
                return Problem(statusCode: StatusCodes.Status502BadGateway, title: "Could not retrieve this video.");
            }
        }

        private IActionResult InvalidVideoUrl()
            => Problem(statusCode: StatusCodes.Status400BadRequest, title: "Enter a valid YouTube video URL.");

        public sealed record ManifestRequest(string Url);
    }
}
