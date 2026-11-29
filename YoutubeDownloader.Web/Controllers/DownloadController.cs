using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using YoutubeDownloader.Infrastructure.Services;

namespace YoutubeDownloader.Web.Controllers
{
    [ApiController]
    [Route("api/download")]
    public class DownloadController(DownloadStorage storage) : ControllerBase
    {
        [HttpGet("{id:guid}")]
        public IActionResult Download(Guid id)
        {
            Response.Headers.CacheControl = "private, no-store";
            if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var ownerId))
                return NotFound();

            var download = storage.TryOpen(id, ownerId);
            if (download is null)
                return NotFound();

            Response.RegisterForDispose(download);
            var entityTag = new EntityTagHeaderValue($"\"{id:N}\"");
            return File(download.Stream, "application/octet-stream", download.FileName,
                lastModified: null, entityTag, enableRangeProcessing: true);
        }
    }
}
