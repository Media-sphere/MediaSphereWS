using MediaSphereCore.Links;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Services;
using MediaSphereWS.Models;
using Microsoft.AspNetCore.Mvc;

namespace MediaSphereWS.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DownloadController : ControllerBase {
    private readonly IEnumerable<IDebriderPlugin> _debriderPlugins;
    private readonly IDownloadService _downloadService;

    public DownloadController(IEnumerable<IDebriderPlugin> debriderPlugins, IDownloadService downloadService) {
        _debriderPlugins = debriderPlugins;
        _downloadService = downloadService;
    }

    [HttpPost]
    public async Task<IActionResult> Download([FromBody] DownloadRequest request) {
        if (request.Link is null || string.IsNullOrEmpty(request.Link.Url)) {
            return BadRequest("A valid MediaLink is required.");
        }

        // Find a debrider that can handle this link (now mandatory for all links)
        IDebriderPlugin? debrider = _debriderPlugins.FirstOrDefault(p => p.CanDebride(request.Link));
        
        if (debrider is null) {
            return NotFound($"No debrider found that supports the provided link for '{request.Link.Url}'.");
        }

        try {
            // Always debride the link
            MediaLink finalLink = await debrider.DebrideAsync(request.Link);
            // Add the debrided link to the download queue
            await _downloadService.AddToQueueAsync(finalLink, request.TargetPath);
            return Accepted($"Download of {finalLink.Url} has been queued.");
        } catch (Exception ex) {
            return StatusCode(500, $"An error occurred while processing the link: {ex.Message}");
        }
    }
}
