using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Plugins.Sources;

namespace MediaSphereWS.Services;

[RegisterTransient]
public class SourcePluginService(IEnumerable<ISourcePlugin> sourcePlugins) : ISourcePluginService {
   private readonly IEnumerable<ISourcePlugin> _sourcePlugins = sourcePlugins;

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type) {
      if (string.IsNullOrWhiteSpace(query)) {
         return [];
      }

      IEnumerable<Task<IEnumerable<MediaBase>>> searchTasks = _sourcePlugins
          .Where(p => p.IsReady && p.GetSupportedMediaTypes().Contains(type) && p.CanSearch(type))
          .Select(p => p.SearchAsync(query, type));

      IEnumerable<IEnumerable<MediaBase>> results = await Task.WhenAll(searchTasks);
      return results.SelectMany(r => r).ToList();
   }

   public async Task<IEnumerable<MediaBase>> GetLatestMediaAsync(MediaType type) {
      IEnumerable<Task<IEnumerable<MediaBase>>> tasks = _sourcePlugins
          .Where(p => p.IsReady && p.GetSupportedMediaTypes().Contains(type) && p.CanGetLatests(type))
          .Select(p => p.GetLatestsAsync(type));

      IEnumerable<IEnumerable<MediaBase>> results = await Task.WhenAll(tasks);
      return results.SelectMany(r => r).ToList();
   }
}
