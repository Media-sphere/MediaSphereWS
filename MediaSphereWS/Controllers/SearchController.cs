using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Plugins.Sources;
using Microsoft.AspNetCore.Mvc;

namespace MediaSphereWS.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SearchController(IEnumerable<ISourcePlugin> sourcePlugins) : ControllerBase {
   private readonly IEnumerable<ISourcePlugin> _sourcePlugins = sourcePlugins;

   [HttpGet]
   public async Task<IActionResult> Search([FromQuery] string query, [FromQuery] MediaType type) {
      if (string.IsNullOrWhiteSpace(query)) {
         return BadRequest("A search query is required.");
      }

      var results = new List<MediaBase>();
      var searchTasks = new List<Task<IEnumerable<MediaBase>>>();

      foreach (ISourcePlugin plugin in _sourcePlugins) {
         // Only use plugins that support the requested media type
         if (plugin.GetSupportedMediaTypes().Contains(type)) {
            searchTasks.Add(plugin.SearchAsync(query, type));
         }
      }

      var searchResults = await Task.WhenAll(searchTasks);
      foreach (var result in searchResults) {
         results.AddRange(result);
      }

      return Ok(results);
   }
}
