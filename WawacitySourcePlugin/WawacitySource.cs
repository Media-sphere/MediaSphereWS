using MediaSphereCore.Media;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Sources;

namespace WawacitySourcePlugin;

public class WawacitySource : ISourcePlugin, IConfigurablePlugin<WawacityConfig> {
   public string Name => "Wawacity";

   public bool IsReady => false;

   public WawacityConfig Config { get; set; } = new WawacityConfig();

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
