using HtmlAgilityPack;
using MediaSphereCore.Enums;
using MediaSphereCore.Helpers;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Reflection;

namespace WawacitySourcePlugin;

public class Wawacity(ILogger<Wawacity> logger, IPluginService pluginService, IHttpService http, IVideoMediaInfoParserService mediaInfoParserService) : ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<WawacityConfig> {
   private readonly ILogger<Wawacity> _logger = logger;
   private readonly IPluginService _pluginService = pluginService;
   private readonly IHttpService _http = http;
   private readonly IVideoMediaInfoParserService _mediaInfoParserService = mediaInfoParserService;

   public string Name => "Wawacity";
   public string? Description => GetType().Assembly.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description;
   public string Version => GetType().Assembly.GetName().Version?.ToString() ?? "1.0.0";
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
      if (string.IsNullOrWhiteSpace(Config.BaseUrl)) {
         _logger.LogWarning("Wawacity plugin is not configured. Please provide a valid domain.");
         return;
      }
      await CheckDomainAsync();
      // Start periodic check in background
      _ = Task.Run(async () => {
         while (true) {
            await Task.Delay(TimeSpan.FromHours(6));
            await CheckDomainAsync();
            _pluginService.SaveConfig(this);
         }
      });
   }

   private async Task CheckDomainAsync() {
      try {
         // Use a fresh HttpClient to bypass potential DNS caching in the shared service
         using HttpClient client = new HttpClient(new SocketsHttpHandler {
            PooledConnectionLifetime = TimeSpan.Zero // Force new connection
         }) {
            Timeout = TimeSpan.FromSeconds(30)
         };
         // Set User Agent as Wawacity blocks default/empty agents
         client.DefaultRequestHeaders.Add("User-Agent", _http.UserAgent);

         HttpResponseMessage response = await client.GetAsync(new Uri(Config.BaseUrl));
         if (response.IsSuccessStatusCode) {
            string currentUrl = response.RequestMessage!.RequestUri!.ToString();
            if (Config.BaseUrl != currentUrl) {
               _logger.LogInformation("Wawacity domain changed to : {domain}", currentUrl);
               Config.BaseUrl = currentUrl;
            }
            IsReady = true;
         } else {
            _logger.LogWarning("Wawacity check failed with status code: {StatusCode}", response.StatusCode);
            IsReady = false;
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "Unable to check Wawacity domain");
         IsReady = false;
      }
   }

   public async Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      string url = $"{Config.BaseUrl}?p={MapMediaTypeToFilterQueryStringKey(type)}&no-bluray";
      string html = await _http.GetStringAsync(url);
      return ProcessResult(html, type);
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      List<MediaBase> allResults = [];
      // We increase the default limit to allow more results from the 3 pages
      int effectiveLimit = limit == 20 ? 60 : limit;

      for (int page = 1; page <= 3; page++) {
         string url = $"{Config.BaseUrl}?search={query}&p={MapMediaTypeToFilterQueryStringKey(type)}&page={page}";
         try {
            string html = await _http.GetStringAsync(url);
            var results = ProcessResult(html, type, effectiveLimit - allResults.Count);
            if (!results.Any()) break;
            allResults.AddRange(results);
            if (allResults.Count >= effectiveLimit) break;
         } catch (Exception ex) {
            _logger.LogError(ex, "Error searching Wawacity page {page} for {query}", page, query);
            break;
         }
      }
      return allResults;
   }

   private bool IsVideoType(MediaType mediaType) {
      return mediaType == MediaType.Movie || mediaType == MediaType.Series || mediaType == MediaType.Anime || mediaType == MediaType.Episode || mediaType == MediaType.Video;
   }

   private List<MediaBase> ProcessResult(string htmlPage, MediaType mediaType, int limit = 20) {
      HtmlDocument doc = HtmlHelper.LoadDocument(htmlPage);
      HtmlNodeCollection? blocks = doc.DocumentNode.SelectNodes(".//*[contains(concat(\" \",normalize-space(@class),\" \"),\" wa-sub-block \")][contains(concat(\" \",normalize-space(@class),\" \"),\" wa-post-detail-item \")]");
      List<MediaBase> results = [];
      if (blocks == null) return results;

      foreach (var block in blocks.Take(limit)) {
         HtmlNode titleNode = block.SelectSingleNode(".//*[contains(concat(\" \",normalize-space(@class),\" \"),\" wa-sub-block-title \")]/a");
         HtmlNode imageNode = block.SelectSingleNode(".//img");
         HtmlNode yearNode = block.SelectSingleNode(".//li[4]/b");

         if (titleNode == null || imageNode == null) continue;

         string rawTitle = WebUtility.HtmlDecode(WebUtility.HtmlDecode(titleNode.InnerText.Trim()));
         string rawYear = yearNode.InnerText.Trim();
         string relativeUrl = titleNode.Attributes["href"]?.Value ?? string.Empty;
         string sourceId = relativeUrl.TrimStart('/');

         MediaBase media;
         // For MediaType.Video
         if (IsVideoType(mediaType)) {
            VideoMediaInfo mediaInfo = _mediaInfoParserService.ParseMediaTitle(rawTitle, mediaType);
            media = mediaType switch {
               // Fallback to MovieMedia for generic video
               _ => new MovieMedia {
                  Title = mediaInfo.Title,
                  Year = int.Parse(rawYear),
                  //Year = mediaInfo.Year,
                  SourceId = sourceId,
                  Image = $"{Config.BaseUrl}{imageNode.Attributes["src"].Value.TrimStart('/')}",
                  SourceName = Name,
                  Quality = mediaInfo.Quality,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList()
               },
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

   public async Task<IEnumerable<MediaBase>> GetMediaDetailsAsync(MediaBase media) {
      string url = $"{Config.BaseUrl}{media.SourceId}";
      try {
         string html = await _http.GetStringAsync(url);
         HtmlDocument doc = HtmlHelper.LoadDocument(html);
         HtmlNode? synopsisNode = doc.DocumentNode.SelectSingleNode("//*[@id=\"detail-page\"]/div[3]/div[2]/p[1]");
         media.Description = WebUtility.HtmlDecode(synopsisNode?.InnerText.Trim());
         var links = ParseLinks(doc);
         media.Links = links;

         return [media];
      } catch (Exception ex) {
         _logger.LogError(ex, "Error fetching details for {SourceId}", media.SourceId);
         return [media];
      }
   }

   private List<MediaLink> ParseLinks(HtmlDocument doc) {
      List<MediaLink> results = [];

      HtmlNodeCollection? linkNodes = doc.DocumentNode.SelectNodes("//table[@id=\"DDLLinks\"]//tr[position() > 1]//a");
      if (linkNodes is not null) {
         foreach (HtmlNode linkNode in linkNodes) {
            string href = linkNode.GetAttributeValue("href", "");
            results.Add(new MediaLink {
               Url = href,
               Protocol = LinkProtocol.Direct,
            });
         }
      }
      results.Reverse();
      return results;
   }
}
