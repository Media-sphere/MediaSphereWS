using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services;

[RegisterTransient]
public class SourcePluginService(IEnumerable<ISourcePlugin> sourcePlugins, IMediaAggregationService aggregationService) : ISourcePluginService {
   private readonly IEnumerable<ISourcePlugin> _sourcePlugins = sourcePlugins;
   private readonly IMediaAggregationService _aggregationService = aggregationService;

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type) {
      if (string.IsNullOrWhiteSpace(query)) {
         return [];
      }

      IEnumerable<Task<IEnumerable<MediaBase>>> searchTasks = _sourcePlugins
          .Where(p => p.IsReady && p.GetSupportedMediaTypes().Contains(type) && p.CanSearch(type))
          .Select(p => p.SearchAsync(query, type));

      IEnumerable<IEnumerable<MediaBase>> results = await Task.WhenAll(searchTasks);
      var allResults = results.SelectMany(r => r);

      return _aggregationService.Aggregate(allResults).ToList();
   }

   public async Task<IEnumerable<MediaBase>> GetLatestMediaAsync(MediaType type) {
      IEnumerable<Task<IEnumerable<MediaBase>>> tasks = _sourcePlugins
          .Where(p => p.IsReady && p.GetSupportedMediaTypes().Contains(type) && p.CanGetLatests(type))
          .Select(p => p.GetLatestsAsync(type));

      IEnumerable<IEnumerable<MediaBase>> results = await Task.WhenAll(tasks);
      var allResults = results.SelectMany(r => r);

      return _aggregationService.Aggregate(allResults).ToList();
   }

   public async Task<IEnumerable<MediaBase>> GetMediaDetailsAsync(MediaBase media) {
      ISourcePlugin? plugin = _sourcePlugins.FirstOrDefault(p => p.Name == media.SourceName);
      if (plugin == null || !plugin.IsReady) {
         return [media];
      }

      return await plugin.GetMediaDetailsAsync(media);
   }
}
