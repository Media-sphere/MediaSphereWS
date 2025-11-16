using MediaSphereCore.Media;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using Microsoft.Extensions.Logging;

namespace WawacitySourcePlugin;

public class Wawacity(ILogger<Wawacity> logger, IPluginService pluginService) : ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<WawacityConfig> {
   private readonly ILogger<Wawacity> _logger = logger;
   private readonly IPluginService _pluginService = pluginService;

   public string Name => "Wawacity";

   public bool IsReady { get; private set; } = false;

   public WawacityConfig Config { get; set; } = new WawacityConfig();

   public Task InitializeAsync() {
      _pluginService.SaveConfig(this);
      _logger.LogInformation("Initializing Wawacity plugin...");
      if (string.IsNullOrWhiteSpace(Config.Domain)) {
         _logger.LogWarning("Wawacity plugin is not configured. Please provide a valid domain.");
         return Task.CompletedTask;
      }
      IsReady = true;
      return Task.CompletedTask;
   }

   // TODO : Subcategories
   public bool CanGetLatests(MediaType mediaType) => true;

   public bool CanSearch(MediaType mediaType) => true;

   public Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      throw new NotImplementedException();
   }

   public IEnumerable<MediaType> GetSupportedMediaTypes() {
      yield return MediaType.Movie;
      yield return MediaType.Series;
      yield return MediaType.Anime;
      yield return MediaType.Software;
      yield return MediaType.Music;
      yield return MediaType.Book;
   }

   public Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      throw new NotImplementedException();
   }
}
