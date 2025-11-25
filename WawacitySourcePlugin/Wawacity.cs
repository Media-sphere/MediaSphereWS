using MediaSphereCore.Media;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using Microsoft.Extensions.Logging;

namespace WawacitySourcePlugin;

public class Wawacity(ILogger<Wawacity> logger, IPluginService pluginService, IHttpService http) : ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<WawacityConfig> {
   private readonly ILogger<Wawacity> _logger = logger;
   private readonly IPluginService _pluginService = pluginService;
   private readonly IHttpService _http = http;

   public string Name => "Wawacity";

   public bool IsReady { get; private set; } = false;

   public WawacityConfig Config { get; set; } = new WawacityConfig();

   public async Task InitializeAsync() {
      _pluginService.SaveConfig(this);
      _logger.LogInformation("Initializing Wawacity plugin...");
      if (string.IsNullOrWhiteSpace(Config.Domain)) {
         _logger.LogWarning("Wawacity plugin is not configured. Please provide a valid domain.");
         return;
      }
      try {
         HttpResponseMessage response = await _http.GetAsync(new Uri(Config.Domain));
         if (response.IsSuccessStatusCode) {
            string currentUrl = response.RequestMessage!.RequestUri!.ToString();
            if (Config.Domain != currentUrl) {
               _logger.LogInformation("Wawacity domain changed to : {domain}", currentUrl);
               Config.Domain = currentUrl;
               _pluginService.SaveConfig(this);
            }
            
            IsReady = true;
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "Unable to get Wawacity");
      }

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
