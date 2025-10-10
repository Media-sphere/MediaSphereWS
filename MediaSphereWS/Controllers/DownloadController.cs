using MediaSphereWS.Infrastructure.Messaging;
using MediaSphereWS.Models;
using Microsoft.AspNetCore.Mvc;

namespace MediaSphereWS.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DownloadController : ControllerBase {
    private readonly DebridingChannel _debridingChannel;

    public DownloadController(DebridingChannel debridingChannel) {
        _debridingChannel = debridingChannel;
    }

    [HttpPost]
    public async Task<IActionResult> Download([FromBody] DownloadRequest request) {
        if (request.Media is null || request.Media.Links.Count == 0) {
            return BadRequest("A valid Media object with at least one link is required.");
        }

        // Enqueue the request for background processing
        DebridingItem item = new DebridingItem(request);
        await _debridingChannel.Writer.WriteAsync(item);

        return Accepted($"Request to download {request.Media.Title} has been queued for debriding.");
    }
}
