using MediaSphereCore.Links;
using MediaSphereCore.Plugins.Debriders;
using Microsoft.AspNetCore.Mvc;

namespace MediaSphereWS.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DownloadController : ControllerBase {
   private readonly IEnumerable<IDebriderPlugin> _debriderPlugins;

   public DownloadController(IEnumerable<IDebriderPlugin> debriderPlugins) {
      _debriderPlugins = debriderPlugins;
   }

   [HttpPost]
   public async Task<IActionResult> Download([FromBody] MediaLink link) {
      if (link == null || string.IsNullOrEmpty(link.Url)) {
         return BadRequest("A valid MediaLink is required.");
      }
      // Find a debrider that can handle this link
      IDebriderPlugin? debrider = _debriderPlugins.FirstOrDefault(p => p.CanDebride(link));

      if (debrider is null) {
         return NotFound($"No debrider found that supports the provided link for '{link.Url}'.");
      }

      try {
         var debridedLink = await debrider.DebrideAsync(link);
         // TODO: Pass the debrided link to a download service.
         // For now, we just return the debrided link.
         return Ok(debridedLink);
      } catch (Exception ex) {
         // Log the exception (logging service to be added)
         return StatusCode(500, $"An error occurred while debriding the link: {ex.Message}");
      }
   }
}
