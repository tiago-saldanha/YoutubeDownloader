using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using YoutubeDownloader.Application.Services;
using YoutubeDownloader.Domain.Commands;

namespace YoutubeDownloader.Web.Controllers
{
    [ApiController]
    [Route("api/jobs")]
    public sealed class DownloadJobsController(DownloadJobQueue queue) : ControllerBase
    {
        [HttpPost]
        [Consumes("application/json")]
        public IActionResult Create(DownloadCommand command)
        {
            if (!TryGetOwner(out var ownerId))
                return Unauthorized();

            return queue.Enqueue(ownerId, command, out var job) switch
            {
                DownloadJobQueue.Admission.Accepted => AcceptedAtAction(nameof(Get), new { id = job!.Id }, job),
                DownloadJobQueue.Admission.Invalid => BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Choose a valid video, format and resolution."
                }),
                DownloadJobQueue.Admission.SessionLimit => Busy(StatusCodes.Status429TooManyRequests, "This session has too many active jobs."),
                _ => Busy(StatusCodes.Status503ServiceUnavailable, "The download queue is full.")
            };
        }

        [HttpGet]
        public IActionResult List()
        {
            if (!TryGetOwner(out var ownerId))
                return Unauthorized();

            return Ok(queue.List(ownerId));
        }

        [HttpGet("{id:guid}")]
        public IActionResult Get(Guid id)
            => TryGetOwner(out var ownerId) && queue.Get(ownerId, id) is { } job ? Ok(job) : NotFound();

        [HttpDelete("{id:guid}")]
        public IActionResult Cancel(Guid id)
            => TryGetOwner(out var ownerId) && queue.Cancel(ownerId, id) is { } job ? Ok(job) : NotFound();

        private bool TryGetOwner(out Guid ownerId)
        {
            Response.Headers.CacheControl = "private, no-store";
            return Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out ownerId);
        }

        private IActionResult Busy(int status, string title)
        {
            Response.Headers.RetryAfter = "5";
            return StatusCode(status, new ProblemDetails { Status = status, Title = title });
        }
    }
}
