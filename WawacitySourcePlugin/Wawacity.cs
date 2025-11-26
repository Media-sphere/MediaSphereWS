using HtmlAgilityPack;
using MediaSphereCore.Helpers;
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
   // TODO : Subcategories
   public bool CanGetLatests(MediaType mediaType) => true;
   public bool CanSearch(MediaType mediaType) => true;
   public IEnumerable<MediaType> GetSupportedMediaTypes() {
      yield return MediaType.Movie;
      yield return MediaType.Series;
      yield return MediaType.Anime;
      yield return MediaType.Software;
      yield return MediaType.Music;
      yield return MediaType.Book;
   }

   public async Task InitializeAsync() {
      _pluginService.SaveConfig(this);
      _logger.LogInformation("Initializing Wawacity plugin...");
      if (string.IsNullOrWhiteSpace(Config.BaseUrl)) {
         _logger.LogWarning("Wawacity plugin is not configured. Please provide a valid domain.");
         return;
      }
      try {
         HttpResponseMessage response = await _http.GetAsync(new Uri(Config.BaseUrl));
         if (response.IsSuccessStatusCode) {
            string currentUrl = response.RequestMessage!.RequestUri!.ToString();
            if (Config.BaseUrl != currentUrl) {
               _logger.LogInformation("Wawacity domain changed to : {domain}", currentUrl);
               Config.BaseUrl = currentUrl;
               _pluginService.SaveConfig(this);
            }

            IsReady = true;
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "Unable to get Wawacity");
      }

   }

   public async Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      string url = $"{Config.BaseUrl}?p={MapMediaTypeToFilterQueryStringKey(type)}&no-bluray";
      string html = await _http.GetStringAsync(url);
      return ProcessResult(html);
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      string url = $"{Config.BaseUrl}?search={query}&p={MapMediaTypeToFilterQueryStringKey(type)}";
      string html = await _http.GetStringAsync(url);
      return ProcessResult(html);
   }

   private List<MediaBase> ProcessResult(string htmlPage, int limit = 20) {
      HtmlDocument doc = HtmlHelper.LoadDocument(htmlPage);
      HtmlNodeCollection blocks = doc.DocumentNode.SelectNodes(".//*[contains(concat(\" \",normalize-space(@class),\" \"),\" wa-sub-block \")][contains(concat(\" \",normalize-space(@class),\" \"),\" wa-post-detail-item \")]");
      List<MediaBase> results = [];
      foreach (var block in blocks.Take(limit)) {
         HtmlNode titleNode = block.SelectSingleNode(".//*[contains(concat(\" \",normalize-space(@class),\" \"),\" wa-sub-block-title \")]/a");
         HtmlNode imageNode = block.SelectSingleNode(".//img");
         HtmlNode descritionNode = block.SelectSingleNode(".//p");
         //HtmlNode details = block.SelectSingleNode(".//*[contains(concat(\" \",normalize-space(@class),\" \"),\" wa-post-detail-list \")]");
         MovieMedia media = new MovieMedia {
            Title = titleNode.InnerText,
            Image = $"{Config.BaseUrl}{imageNode.Attributes["src"].Value[1..]}",
            SourceName = Name,
            //Language = Language.Unknown,
         };
         results.Add(media);
      }
      return results;
   }

   private static string MapMediaTypeToFilterQueryStringKey(MediaType mediaType) {
      return mediaType switch {
          MediaType.Movie => "films",
          MediaType.Series => "series",
          MediaType.Music => "musiques",
          MediaType.Book => "ebooks",
          MediaType.Anime => "mangas",
          MediaType.Software => "logiciels",
          MediaType.Video => "autres-videos",
          _ => ""
      };
   }
}
