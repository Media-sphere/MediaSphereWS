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

namespace CpasbienSourcePlugin;

public class Warez(ILogger<Warez> logger, IPluginService pluginService, IHttpService http, IVideoMediaInfoParserService mediaInfoParserService) : ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<WarezConfig> {
   private readonly ILogger<Warez> _logger = logger;
   private readonly IPluginService _pluginService = pluginService;
   private readonly IHttpService _http = http;
   private readonly IVideoMediaInfoParserService _mediaInfoParserService = mediaInfoParserService;

   public string Name => "Warez";
   public string? Description => GetType().Assembly.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description;
   public string Version => GetType().Assembly.GetName().Version?.ToString()!;
   public bool IsReady { get; private set; } = false;
   public WarezConfig Config { get; set; } = new WarezConfig();
   public async Task InitializeAsync() {
      if (string.IsNullOrWhiteSpace(Config.BaseUrl)) {
         _logger.LogWarning("Warez plugin is not configured. Please provide a valid domain.");
         return;
      }
      // Normalisation
      Config.BaseUrl = Config.BaseUrl.TrimEnd('/');
      IsReady = true;
   }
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

   public async Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      string url = $"{Config.BaseUrl}/category/{MapMediaTypeToCategoryRouteString(type)}";
      string html = await _http.GetStringAsync(url);
      return ProcessResult(html, type);
   }

   public async Task<IEnumerable<MediaBase>> GetMediaDetailsAsync(MediaBase media) {
      string url = $"{Config.BaseUrl}/detail/{media.SourceId}";
      try {
         string html = await _http.GetStringAsync(url);
         HtmlDocument doc = HtmlHelper.LoadDocument(html);
         HtmlNode? descriptionNode = doc.DocumentNode.SelectSingleNode("//div[@id='torrentsdesc']");
         HtmlNode? imageNode = doc.DocumentNode.SelectSingleNode("//div[@id='torrentsimage']/img");
         HtmlNode? magnetNode = doc.DocumentNode.SelectSingleNode("//a[starts-with(@href, 'magnet:')]");
         HtmlNode? torrentNode = doc.DocumentNode.SelectSingleNode("//a[starts-with(@href, '/get_torrents/')]");
         media.Description = WebUtility.HtmlDecode(descriptionNode?.InnerText.Trim());
         media.Image = imageNode.Attributes["src"].Value;
         media.Links.Clear();
         if (magnetNode is not null) {
            media.Links.Add(new MediaLink {
               Protocol = LinkProtocol.Torrent,
               TorrentType = TorrentLinkType.Magnet,
               Url = magnetNode.Attributes["href"].Value
            });
         }
         if (torrentNode is not null) {
            media.Links.Add(new MediaLink {
               Protocol = LinkProtocol.Torrent,
               TorrentType = TorrentLinkType.TorrentFile,
               Url = $"{Config.BaseUrl}{torrentNode.Attributes["href"].Value}"
            });
         }
         return [media];
      } catch (Exception ex) {
         _logger.LogError(ex, "Error fetching details for {SourceId}", media.SourceId);
         return [media];
      }
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      List<MediaBase> allResults = [];
      int effectiveLimit = limit == 20 ? 100 : limit;

      for (int page = 0; page <= 5; page++) {
         string url = $"{Config.BaseUrl}/recherche/{query}/{(50 * page) + 1}";
         try {
            string html = await _http.GetStringAsync(url);
            var results = ProcessResult(html, type, effectiveLimit - allResults.Count);
            if (results.Count == 0) break;
            allResults.AddRange(results);
            if (allResults.Count >= effectiveLimit) break;
            // TODO : Refacto
            // Vérifie qu'il y a plusieurs pages de résultats
            HtmlDocument doc = HtmlHelper.LoadDocument(html);
            HtmlNodeCollection? rows = doc.DocumentNode.SelectNodes("//table[contains(@class,'table')]/tbody/tr");
            if (rows.Count < 50) break;
         } catch (Exception ex) {
            _logger.LogError(ex, "Error searching Wawacity page {page} for {query}", page, query);
            break;
         }
      }
      return allResults;
   }

   private bool IsVideoType(MediaType mediaType) {
      return mediaType == MediaType.Movie || 
         mediaType == MediaType.Series || 
         mediaType == MediaType.Anime || 
         mediaType == MediaType.Episode || 
         mediaType == MediaType.Video;
   }

   private static string MapMediaTypeToCategoryRouteString(MediaType mediaType) {
      return mediaType switch {
         MediaType.Movie => "films",
         MediaType.Series => "series",
         MediaType.Music => "musiques",
         MediaType.Book => "ebooks",
         MediaType.Anime => "animes",
         MediaType.Software => "logiciels",
         _ => ""
      };
   }

   private List<MediaBase> ProcessResult(string htmlPage, MediaType mediaType, int limit = 20) {
      HtmlDocument doc = HtmlHelper.LoadDocument(htmlPage);
      HtmlNodeCollection? rows = doc.DocumentNode.SelectNodes("//table[contains(@class,'table')]/tbody/tr");
      if (rows is null) return [];
      List<MediaBase> results = [];
      foreach (var row in rows.Take(limit)) {
         HtmlNode titleNode = row.SelectSingleNode(".//td[2]/div/a");
         HtmlNode categoryNode = row.SelectSingleNode(".//td[1]/a");

         if (titleNode == null || categoryNode == null) continue;

         string rawTitle = WebUtility.HtmlDecode(WebUtility.HtmlDecode(titleNode.InnerText.Trim()));
         string relativeUrl = titleNode.Attributes["href"]?.Value ?? string.Empty;
         string sourceIdPrefix = "/detail/";
         string categoryPrefix = "/category/";

         string sourceId = relativeUrl.StartsWith(sourceIdPrefix)
             ? relativeUrl[sourceIdPrefix.Length..]
             : relativeUrl;

         string category = categoryNode.Attributes["href"]?.Value[categoryPrefix.Length..] ?? string.Empty;
         if (MapMediaTypeToCategoryRouteString(mediaType) != category) {
            continue;
         }

         MediaBase media;
         if (IsVideoType(mediaType)) {
            VideoMediaInfo mediaInfo = _mediaInfoParserService.ParseMediaTitle(rawTitle, mediaType);
            if (mediaType == MediaType.Anime) {
               media = new EpisodeMedia {
                  SourceId = sourceId,
                  SourceName = Name,
                  Title = mediaInfo.Title,
                  Year = mediaInfo.Year,
                  Quality = mediaInfo.Quality,
                  Codec = mediaInfo.Codec,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList(),
                  SeasonNumber = mediaInfo.Season ?? 0,
                  EpisodeNumber = mediaInfo.Episode ?? 0
               };
            } else {
               media = new MovieMedia {
                  Title = mediaInfo.Title,
                  Year = mediaInfo.Year,
                  SourceId = sourceId,
                  SourceName = Name,
                  Quality = mediaInfo.Quality,
                  Codec = mediaInfo.Codec,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList()
               };
            }
         } else {
            throw new NotImplementedException();
         }

         results.Add(media);
      }
      return results;
   }
}
