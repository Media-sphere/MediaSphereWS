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

namespace WawacitySourcePlugin;

public class Wawacity(ILogger<Wawacity> logger, IPluginService pluginService, IHttpService http, IVideoMediaInfoParserService mediaInfoParserService) : PluginBase, ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<WawacityConfig> {
   private readonly ILogger<Wawacity> _logger = logger;
   private readonly IPluginService _pluginService = pluginService;
   private readonly IHttpService _http = http;
   private readonly IVideoMediaInfoParserService _mediaInfoParserService = mediaInfoParserService;
   public WawacityConfig Config { get; set; } = new WawacityConfig();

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
      _pluginService.ScheduleRecurring(this, "DomainCheck", TimeSpan.FromHours(6), async (ct) => {
         await CheckDomainAsync(ct);
         _pluginService.SaveConfig(this);
      });
      return;
   }

   private async Task CheckDomainAsync(CancellationToken ct) {
      try {
         // Use a fresh HttpClient to bypass potential DNS caching in the shared service
         using HttpClient client = new HttpClient(new SocketsHttpHandler {
            PooledConnectionLifetime = TimeSpan.Zero // Force new connection
         }) {
            Timeout = TimeSpan.FromSeconds(30)
         };
         // Set User Agent as Wawacity blocks default/empty agents
         client.DefaultRequestHeaders.Add("User-Agent", _http.UserAgent);

         HttpResponseMessage response = await client.GetAsync(new Uri(Config.BaseUrl), ct);
         if (response.IsSuccessStatusCode) {
            string currentUrl = response.RequestMessage!.RequestUri!.ToString();
            // Normalize trailing slash
            if (!currentUrl.EndsWith('/')) currentUrl += '/';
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
      HtmlDocument doc = HtmlHelper.LoadDocument(html);
      return ProcessResult(doc, type);
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      List<MediaBase> allResults = [];
      int effectiveLimit = limit == 20 ? 120 : limit;
      int totalPages = 1;

      for (int page = 1; page <= totalPages && allResults.Count < effectiveLimit; page++) {
         string url = $"{Config.BaseUrl}?search={query}&p={MapMediaTypeToFilterQueryStringKey(type)}&page={page}";
         try {
            string html = await _http.GetStringAsync(url);
            HtmlDocument doc = HtmlHelper.LoadDocument(html);
            List<MediaBase> pageResults = ProcessResult(doc, type, effectiveLimit - allResults.Count);

            if (!pageResults.Any()) {
               break;
            }

            if (page == 1) {
               totalPages = GetTotalPages(doc);
            }

            allResults.AddRange(pageResults);
         } catch (Exception ex) {
            _logger.LogError(ex, "Error searching Wawacity page {page} for {query}", page, query);
            break;
         }
      }
      return allResults;
   }

   private static int GetTotalPages(HtmlDocument doc) {
      HtmlNode? paginationUl = doc.DocumentNode.SelectSingleNode(".//ul[normalize-space(@class)='pagination']");
      if (paginationUl == null) return 1;

      HtmlNodeCollection? aNodes = paginationUl.SelectNodes(".//a");
      if (aNodes != null && aNodes.Count >= 3) {
         // L'avant-dernier <a> est le numéro de la dernière page disponible
         string text = WebUtility.HtmlDecode(aNodes[aNodes.Count - 2].InnerText.Trim());
         if (int.TryParse(text, out int pages) && pages > 0) {
            return pages;
         }
      }
      return 1;
   }

   private bool IsVideoType(MediaType mediaType) {
      return mediaType == MediaType.Movie || mediaType == MediaType.Series || mediaType == MediaType.Anime || mediaType == MediaType.Episode || mediaType == MediaType.Video;
   }

   private List<MediaBase> ProcessResult(HtmlDocument doc, MediaType mediaType, int limit = 20) {
      List<MediaBase> results = [];
      HtmlNodeCollection? blocks = GetBlocks(doc);
      if (blocks == null) return results;

      foreach (HtmlNode block in blocks.Take(limit)) {
         HtmlNode? titleNode = block.SelectSingleNode(".//*[contains(concat(' ',normalize-space(@class),' '),' wa-sub-block-title ')]/a");
         HtmlNode? imageNode = block.SelectSingleNode(".//img");
         HtmlNode? yearNode = block.SelectSingleNode(".//li[4]/b");

         if (titleNode == null || imageNode == null) continue;

         string rawTitle = WebUtility.HtmlDecode(WebUtility.HtmlDecode(titleNode.InnerText.Trim()));
         string rawYear = yearNode?.InnerText.Trim() ?? "0";
         string relativeUrl = titleNode.Attributes["href"]?.Value ?? string.Empty;
         string sourceId = relativeUrl.TrimStart('/');

         MediaBase media;
         if (IsVideoType(mediaType)) {
            VideoMediaInfo mediaInfo = _mediaInfoParserService.ParseMediaTitle(rawTitle, mediaType);
            media = new MovieMedia {
               Title = mediaInfo.Title,
               Year = int.Parse(rawYear),
               SourceId = sourceId,
               Image = $"{Config.BaseUrl}{imageNode.Attributes["src"]?.Value?.TrimStart('/')}",
               SourceName = Name,
               Quality = mediaInfo.Quality,
               ReleaseType = mediaInfo.ReleaseType,
               AudioLanguages = mediaInfo.AudioLanguages.ToList(),
               Subtitles = mediaInfo.Subtitles.ToList()
            };
         } else {
            throw new NotImplementedException();
         }

         results.Add(media);
      }
      return results;
   }

   private static HtmlNodeCollection? GetBlocks(HtmlDocument doc) {
      return doc.DocumentNode.SelectNodes(".//*[contains(concat(' ',normalize-space(@class),' '),' wa-sub-block ')][contains(concat(' ',normalize-space(@class),' '),' wa-post-detail-item ')]");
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

   public async Task<MediaBase> GetMediaDetailsAsync(MediaBase media) {
      string url = $"{Config.BaseUrl}{media.SourceId}";
      try {
         string html = await _http.GetStringAsync(url);
         HtmlDocument doc = HtmlHelper.LoadDocument(html);
         HtmlNode? synopsisNode = doc.DocumentNode.SelectSingleNode("//*[@id='detail-page']/div[3]/div[2]/p[1]");
         media.Description = WebUtility.HtmlDecode(synopsisNode?.InnerText.Trim());

         HtmlNodeCollection? linkRows = doc.DocumentNode.SelectNodes("//table[@id='DDLLinks']//*[contains(@class,'link-row')]");
         HtmlNode? sizeNode = linkRows?.FirstOrDefault()?.SelectSingleNode(".//td[3]");
         if (sizeNode is not null) {
            string size = WebUtility.HtmlDecode(sizeNode.InnerText.Trim()).Replace('\u00A0', ' ').Trim();
            if (!string.IsNullOrEmpty(size)) {
               media.Size = size;
            }
         }

         media.Links = ParseLinks(linkRows);
         return media;
      } catch (Exception ex) {
         _logger.LogError(ex, "Error fetching details for {SourceId}", media.SourceId);
         return media;
      }
   }

   private static List<MediaLink> ParseLinks(HtmlNodeCollection? linkRows) {
      if (linkRows is null) return [];
      List<MediaLink> results = [];
      foreach (HtmlNode row in linkRows) {
         HtmlNode? linkNode = row.SelectSingleNode(".//a");
         string href = linkNode?.GetAttributeValue("href", "") ?? "";
         if (!string.IsNullOrWhiteSpace(href)) {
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
