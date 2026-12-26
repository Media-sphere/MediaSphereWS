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

namespace Torrent9SourcePlugin;

public class Torrent9(
   ILogger<Torrent9> logger,
   IPluginService pluginService,
   IHttpService http,
   IVideoMediaInfoParserService mediaInfoParserService)
   : PluginBase, ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<Torrent9Config> {

   private const string DetailPrefix = "/detail/";
   private const int PageSize = 50;
   private const int MaxSearchPages = 5;

   private readonly ILogger<Torrent9> _logger = logger;
   private readonly IPluginService _pluginService = pluginService;
   private readonly IHttpService _http = http;
   private readonly IVideoMediaInfoParserService _mediaInfoParserService = mediaInfoParserService;

   public Torrent9Config Config { get; set; } = new Torrent9Config();

   public Task InitializeAsync() {
      if (string.IsNullOrWhiteSpace(Config.BaseUrl)) {
         _logger.LogWarning("Torrent9 plugin is not configured. Please provide a valid domain.");
         return Task.CompletedTask;
      }

      string normalized = NormalizeBaseUrl(Config.BaseUrl);
      if (normalized != Config.BaseUrl) {
         Config.BaseUrl = normalized;
         _pluginService.SaveConfig(this);
      }

      IsReady = true;
      return Task.CompletedTask;
   }

   public bool CanGetLatests(MediaType mediaType) => IsSupported(mediaType);
   public bool CanSearch(MediaType mediaType) => IsSupported(mediaType);

   public IEnumerable<MediaType> GetSupportedMediaTypes() {
      yield return MediaType.Movie;
      yield return MediaType.Series;
   }

   public async Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      string? route = MapMediaTypeToRoute(type);
      if (string.IsNullOrEmpty(route)) return [];

      string baseUrl = NormalizeBaseUrl(Config.BaseUrl);
      string url = $"{baseUrl}/category/{route}";

      try {
         string html = await _http.GetStringAsync(url);
         return ParseListPage(html, type);
      } catch (Exception ex) {
         _logger.LogError(ex, "Error fetching latest {MediaType} from Torrent9 ({Url})", type, url);
         return [];
      }
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      if (string.IsNullOrWhiteSpace(query) || !IsSupported(type)) return [];

      string baseUrl = NormalizeBaseUrl(Config.BaseUrl);
      string encodedQuery = Uri.EscapeDataString(query.Trim());
      int effectiveLimit = limit == 20 ? 100 : limit;
      List<MediaBase> allResults = [];

      for (int page = 0; page < MaxSearchPages; page++) {
         int offset = (PageSize * page) + 1;
         string url = $"{baseUrl}/recherche/{encodedQuery}/{offset}";

         try {
            string html = await _http.GetStringAsync(url);
            var (results, totalRowCount) = ParseListPageWithRowCount(html, type, effectiveLimit - allResults.Count);

            if (results.Count > 0) {
               allResults.AddRange(results);
            }

            if (allResults.Count >= effectiveLimit || totalRowCount < PageSize) {
               break;
            }
         } catch (Exception ex) {
            _logger.LogError(ex, "Error searching Torrent9 page {Page} for {Query}", page, query);
            break;
         }
      }

      return allResults;
   }

   public async Task<MediaBase> GetMediaDetailsAsync(MediaBase media) {
      string baseUrl = NormalizeBaseUrl(Config.BaseUrl);
      string url = $"{baseUrl}{DetailPrefix}{media.SourceId}";

      try {
         string html = await _http.GetStringAsync(url);
         ApplyDetailPage(media, html, baseUrl);
      } catch (Exception ex) {
         _logger.LogError(ex, "Error fetching details for {SourceId} from Torrent9", media.SourceId);
      }

      return media;
   }

   internal List<MediaBase> ParseListPage(string htmlPage, MediaType mediaType, int limit = PageSize) =>
      ParseListPageWithRowCount(htmlPage, mediaType, limit).Results;

   internal (List<MediaBase> Results, int TotalRowCount) ParseListPageWithRowCount(string htmlPage, MediaType mediaType, int limit = PageSize) {
      if (string.IsNullOrWhiteSpace(htmlPage)) return ([], 0);

      HtmlDocument doc = HtmlHelper.LoadDocument(StripLeadingNonHtml(htmlPage));
      // Search pages omit <tbody>, so match any <tr> containing <td> cells inside the main table.
      HtmlNodeCollection? rows = doc.DocumentNode.SelectNodes("//table[contains(@class,'table')]//tr[td]");
      if (rows is null || rows.Count == 0) return ([], 0);

      List<MediaBase> results = [];

      foreach (HtmlNode row in rows) {
         if (results.Count >= limit) break;

         HtmlNode? titleNode = row.SelectSingleNode("./td[1]/a");
         if (titleNode is null) continue;

         HtmlNode? categoryIcon = row.SelectSingleNode("./td[1]/i");
         string categoryClass = WebUtility.HtmlDecode(categoryIcon?.GetAttributeValue("class", "") ?? string.Empty).Trim();
         if (!MatchesCategory(categoryClass, mediaType)) continue;

         string rawTitle = WebUtility.HtmlDecode(WebUtility.HtmlDecode(titleNode.InnerText.Trim()));
         if (string.IsNullOrWhiteSpace(rawTitle)) continue;

         string relativeUrl = titleNode.GetAttributeValue("href", string.Empty).Trim();
         string sourceId = relativeUrl.StartsWith(DetailPrefix, StringComparison.OrdinalIgnoreCase)
            ? relativeUrl[DetailPrefix.Length..]
            : relativeUrl;
         if (string.IsNullOrWhiteSpace(sourceId)) continue;

         string? size = row.SelectSingleNode("./td[2]")?.InnerText.Trim();
         if (string.IsNullOrWhiteSpace(size)) size = null;

         MediaBase? media = BuildMediaItem(mediaType, rawTitle, sourceId, size);
         if (media is not null) {
            results.Add(media);
         }
      }

      return (results, rows.Count);
   }

   internal static void ApplyDetailPage(MediaBase media, string htmlPage, string baseUrl) {
      if (string.IsNullOrWhiteSpace(htmlPage)) return;

      HtmlDocument doc = HtmlHelper.LoadDocument(StripLeadingNonHtml(htmlPage));

      HtmlNode? imageNode = doc.DocumentNode.SelectSingleNode("//div[contains(@class,'movie-img')]//img[@src]");
      if (imageNode is not null) {
         string src = WebUtility.HtmlDecode(imageNode.GetAttributeValue("src", string.Empty).Trim());
         if (!string.IsNullOrWhiteSpace(src)) {
            media.Image = ResolveUrl(baseUrl, src);
         }
      }

      HtmlNodeCollection? paragraphs = doc.DocumentNode.SelectNodes("//div[contains(@class,'movie-information')]//p");
      if (paragraphs is not null && paragraphs.Count > 0) {
         List<string> texts = paragraphs
            .Select(p => WebUtility.HtmlDecode(p.InnerText).Trim())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .ToList();

         // Detail pages usually put the release title in the first <p> and the synopsis in the last <p>.
         if (texts.Count >= 2) {
            media.Description = texts[^1];
         } else if (texts.Count == 1 && !string.Equals(texts[0], media.Title, StringComparison.OrdinalIgnoreCase)) {
            media.Description = texts[0];
         }
      }

      if (string.IsNullOrWhiteSpace(media.Size)) {
         HtmlNode? sizeNode = doc.DocumentNode.SelectSingleNode(
            "//div[contains(@class,'movie-information')]//ul[li[1]//strong[contains(text(),'Poids')]]/li[3]");
         string? parsedSize = WebUtility.HtmlDecode(sizeNode?.InnerText ?? string.Empty).Trim();
         if (!string.IsNullOrWhiteSpace(parsedSize)) {
            media.Size = parsedSize;
         }
      }

      HtmlNode? magnetNode = doc.DocumentNode.SelectSingleNode("//a[starts-with(@href, 'magnet:')]");
      HtmlNode? torrentNode = doc.DocumentNode.SelectSingleNode("//a[starts-with(@href, '/get_torrents/')]");

      if (magnetNode is not null || torrentNode is not null) {
         media.Links.Clear();

         if (magnetNode is not null) {
            string magnetHref = WebUtility.HtmlDecode(magnetNode.GetAttributeValue("href", string.Empty).Trim());
            if (!string.IsNullOrWhiteSpace(magnetHref)) {
               media.Links.Add(MediaLink.CreateTorrent(magnetHref, TorrentLinkType.Magnet));
            }
         }

         if (torrentNode is not null) {
            string torrentHref = WebUtility.HtmlDecode(torrentNode.GetAttributeValue("href", string.Empty).Trim());
            if (!string.IsNullOrWhiteSpace(torrentHref)) {
               media.Links.Add(MediaLink.CreateTorrent(ResolveUrl(baseUrl, torrentHref), TorrentLinkType.TorrentFile));
            }
         }
      }
   }

   private MediaBase? BuildMediaItem(MediaType mediaType, string rawTitle, string sourceId, string? size) {
      return mediaType switch {
         MediaType.Movie => BuildMovie(rawTitle, sourceId, size),
         MediaType.Series => BuildSeriesEpisode(rawTitle, sourceId, size),
         _ => null
      };
   }

   private MovieMedia BuildMovie(string rawTitle, string sourceId, string? size) {
      VideoMediaInfo info = _mediaInfoParserService.ParseMediaTitle(rawTitle, MediaType.Movie);
      return new MovieMedia {
         SourceId = sourceId,
         SourceName = Name,
         Title = info.Title,
         Year = info.Year,
         Quality = info.Quality,
         ReleaseType = info.ReleaseType,
         Codec = info.Codec,
         AudioLanguages = info.AudioLanguages?.ToList() ?? [],
         Subtitles = info.Subtitles?.ToList() ?? [],
         Size = size
      };
   }

   private EpisodeMedia BuildSeriesEpisode(string rawTitle, string sourceId, string? size) {
      VideoMediaInfo info = _mediaInfoParserService.ParseMediaTitle(rawTitle, MediaType.Series);
      return new EpisodeMedia {
         SourceId = sourceId,
         SourceName = Name,
         Title = info.Title,
         Year = info.Year,
         Quality = info.Quality,
         ReleaseType = info.ReleaseType,
         Codec = info.Codec,
         AudioLanguages = info.AudioLanguages?.ToList() ?? [],
         Subtitles = info.Subtitles?.ToList() ?? [],
         ParentType = MediaType.Series,
         SeasonNumber = info.Season is > 0 ? info.Season.Value : 1,
         EpisodeNumber = info.Episode ?? 0,
         Size = size
      };
   }

   private static string StripLeadingNonHtml(string html) {
      int idx = html.IndexOf("<!DOCTYPE", StringComparison.OrdinalIgnoreCase);
      if (idx < 0) {
         idx = html.IndexOf("<html", StringComparison.OrdinalIgnoreCase);
      }

      return idx > 0 ? html[idx..] : html;
   }

   private static string ResolveUrl(string baseUrl, string href) {
      if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
          href.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) {
         return href;
      }

      return href.StartsWith('/')
         ? $"{baseUrl}{href}"
         : $"{baseUrl}/{href}";
   }

   private static string NormalizeBaseUrl(string url) => url.Trim().TrimEnd('/');

   private static bool IsSupported(MediaType mediaType) =>
      mediaType is MediaType.Movie or MediaType.Series;

   private static string? MapMediaTypeToRoute(MediaType mediaType) => mediaType switch {
      MediaType.Movie => "films",
      MediaType.Series => "series",
      _ => null
   };

   private static bool MatchesCategory(string categoryClass, MediaType mediaType) {
      if (string.IsNullOrWhiteSpace(categoryClass)) return false;

      return mediaType switch {
         MediaType.Movie => string.Equals(categoryClass, "Films", StringComparison.OrdinalIgnoreCase),
         MediaType.Series => string.Equals(categoryClass, "Séries", StringComparison.OrdinalIgnoreCase)
                             || string.Equals(categoryClass, "Series", StringComparison.OrdinalIgnoreCase),
         _ => false
      };
   }
}
