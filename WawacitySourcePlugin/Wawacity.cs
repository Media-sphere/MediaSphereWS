using HtmlAgilityPack;
using MediaSphereCore.Helpers;
using MediaSphereCore.Media;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using Microsoft.Extensions.Logging;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Enums;

namespace WawacitySourcePlugin;

public class Wawacity(ILogger<Wawacity> logger, IPluginService pluginService, IHttpService http, IVideoMediaInfoParserService mediaInfoParserService) : ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<WawacityConfig> {
   private readonly ILogger<Wawacity> _logger = logger;
   private readonly IPluginService _pluginService = pluginService;
   private readonly IHttpService _http = http;
   private readonly IVideoMediaInfoParserService _mediaInfoParserService = mediaInfoParserService;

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
      return ProcessResult(html, type);
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      string url = $"{Config.BaseUrl}?search={query}&p={MapMediaTypeToFilterQueryStringKey(type)}";
      string html = await _http.GetStringAsync(url);
      return ProcessResult(html, type, limit);
   }

   private bool IsVideoType(MediaType mediaType) {
      return mediaType == MediaType.Movie || mediaType == MediaType.Series || mediaType == MediaType.Anime || mediaType == MediaType.Episode || mediaType == MediaType.Video;
   }

   private List<MediaBase> ProcessResult(string htmlPage, MediaType mediaType, int limit = 20) {
      HtmlDocument doc = HtmlHelper.LoadDocument(htmlPage);
      HtmlNodeCollection blocks = doc.DocumentNode.SelectNodes(".//*[contains(concat(\" \",normalize-space(@class),\" \"),\" wa-sub-block \")][contains(concat(\" \",normalize-space(@class),\" \"),\" wa-post-detail-item \")]");
      List<MediaBase> results = [];
      foreach (var block in blocks.Take(limit)) {
         HtmlNode titleNode = block.SelectSingleNode(".//*[contains(concat(\" \",normalize-space(@class),\" \"),\" wa-sub-block-title \")]/a");
         HtmlNode imageNode = block.SelectSingleNode(".//img");

         if (titleNode == null || imageNode == null) continue;

         string rawTitle = titleNode.InnerText.Trim();
         string relativeUrl = titleNode.Attributes["href"]?.Value ?? string.Empty;
         string sourceId = relativeUrl.TrimStart('/');

         MediaBase media;
         if (IsVideoType(mediaType)) {
            VideoMediaInfo mediaInfo = _mediaInfoParserService.ParseMediaTitle(rawTitle, mediaType);
            media = mediaType switch {
               MediaType.Movie => new MovieMedia {
                  Title = mediaInfo.Title,
                  Year = mediaInfo.Year,
                  SourceId = sourceId,
                  Image = $"{Config.BaseUrl}{imageNode.Attributes["src"].Value.TrimStart('/')}",
                  SourceName = Name,
                  Quality = mediaInfo.Quality,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList()
               },
               MediaType.Series or MediaType.Anime => new SeriesMedia {
                  Title = mediaInfo.Title,
                  Year = mediaInfo.Year,
                  SourceId = sourceId,
                  Image = $"{Config.BaseUrl}{imageNode.Attributes["src"].Value.TrimStart('/')}",
                  SourceName = Name,
                  Quality = mediaInfo.Quality,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList()
               },
               MediaType.Episode => new EpisodeMedia {
                  Title = mediaInfo.Title,
                  Year = mediaInfo.Year,
                  SeasonNumber = mediaInfo.Season ?? 0,
                  EpisodeNumber = mediaInfo.Episode ?? 0,
                  SourceId = sourceId,
                  Image = $"{Config.BaseUrl}{imageNode.Attributes["src"].Value.TrimStart('/')}",
                  SourceName = Name,
                  Quality = mediaInfo.Quality,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList()
               },
               // For MediaType.Video
               _ => new MovieMedia {
                  Title = mediaInfo.Title,
                  Year = mediaInfo.Year,
                  SourceId = sourceId,
                  Image = $"{Config.BaseUrl}{imageNode.Attributes["src"].Value.TrimStart('/')}",
                  SourceName = Name,
                  Quality = mediaInfo.Quality,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList()
               },// Fallback to MovieMedia for generic video
            };
         } else {
            // Handle non-video types
            throw new NotImplementedException();
         }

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

   public Task<MediaBase?> GetMediaDetailsAsync(string sourceId, MediaType mediaType) {
      // TODO: Implement actual fetching of details from Wawacity detail page
      // For now, return null or a basic MediaBase object
      return Task.FromResult<MediaBase?>(null);
   }
}
