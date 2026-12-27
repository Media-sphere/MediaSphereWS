using HtmlAgilityPack;
using MediaSphereCore.Enums;
using MediaSphereCore.Helpers;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using System.Net;

namespace NyaaSourcePlugin;

public class Nyaa(IHttpService http, IVideoMediaInfoParserService mediaInfoParserService) : PluginBase, ISourcePlugin, IConfigurablePlugin<NyaaConfig> {
   private const int NyaaPageSize = 75;
   private const int MaxSearchPages = 5;

   private readonly IHttpService _http = http;
   private readonly IVideoMediaInfoParserService _mediaInfoParserService = mediaInfoParserService;
   public NyaaConfig Config { get; set; } = new NyaaConfig();
   public bool CanGetLatests(MediaType mediaType) => true;
   public bool CanSearch(MediaType mediaType) => true;

   public IEnumerable<MediaType> GetSupportedMediaTypes() {
      yield return MediaType.Anime;
      yield return MediaType.Music;
      yield return MediaType.Video;
      yield return MediaType.Software;
   }

   public async Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      string url = string.IsNullOrWhiteSpace(Config.User) ?
        "https://nyaa.si/?f=0&c=1_3" : $"https://nyaa.si/user/{Config.User}?f=0&c=1_3";
      string html = await _http.GetStringAsync(url);
      return ProcessResult(html, type);
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      if (string.IsNullOrWhiteSpace(query)) return [];

      // TODO : Mapping des type de media sur le filtre de recherche
      string baseUrl = string.IsNullOrWhiteSpace(Config.User)
         ? "https://nyaa.si/"
         : $"https://nyaa.si/user/{Config.User}";
      string encodedQuery = Uri.EscapeDataString(query.Trim());
      int effectiveLimit = limit == 20 ? NyaaPageSize * MaxSearchPages : limit;
      List<MediaBase> allResults = [];

      int totalPages = 1;

      for (int page = 1; page <= totalPages && allResults.Count < effectiveLimit; page++) {
         string url = $"{baseUrl}?f=0&c=1_3&q={encodedQuery}&p={page}";
         try {
            string html = await _http.GetStringAsync(url);
            HtmlDocument doc = HtmlHelper.LoadDocument(html);

            if (page == 1) {
               totalPages = Math.Min(GetTotalPages(doc), MaxSearchPages);
            }

            List<MediaBase> pageResults = ProcessResult(doc, type, effectiveLimit - allResults.Count);
            if (pageResults.Count == 0) {
               break;
            }

            allResults.AddRange(pageResults);
         } catch {
            break;
         }
      }

      return allResults;
   }

   private static int GetTotalPages(HtmlDocument doc) {
      HtmlNodeCollection? pageLinks = doc.DocumentNode.SelectNodes(
         "//ul[contains(@class,'pagination')]/li[not(contains(@class,'previous')) and not(contains(@class,'next'))]/a");
      if (pageLinks is null || pageLinks.Count == 0) {
         return 1;
      }

      int maxPage = 1;
      foreach (HtmlNode link in pageLinks) {
         if (int.TryParse(link.InnerText.Trim(), out int pageNum) && pageNum > maxPage) {
            maxPage = pageNum;
         }
      }

      return maxPage;
   }

   private bool IsVideoType(MediaType mediaType) {
      return mediaType == MediaType.Anime || mediaType == MediaType.Video || mediaType == MediaType.Episode;
   }

   private List<MediaBase> ProcessResult(string htmlPage, MediaType mediaType, int limit = 100) =>
      ProcessResult(HtmlHelper.LoadDocument(htmlPage), mediaType, limit);

   private List<MediaBase> ProcessResult(HtmlDocument doc, MediaType mediaType, int limit = 100) {
      HtmlNodeCollection? rows = doc.DocumentNode.SelectNodes("//table[contains(@class,'torrent-list')]/tbody/tr");

      if (rows is null || rows.Count == 0)
         return [];

      List<MediaBase> results = [];
      foreach (var row in rows) {
         if (results.Count >= limit) break;
         // Title is in the 2nd td, in an 'a' tag that is not for comments
         HtmlNode? titleNode = row.SelectSingleNode(".//td[2]/a[not(contains(@class, 'comments'))]");

         // Links for magnet and torrent file
         HtmlNode? magnetNode = row.SelectSingleNode(".//a[contains(@href,'magnet')]");
         HtmlNode? torrentNode = row.SelectSingleNode(".//a[contains(@href,'.torrent')]");

         // Size is in the 4th td
         HtmlNode? sizeNode = row.SelectSingleNode(".//td[4]");

         if (titleNode == null || magnetNode == null || torrentNode == null || sizeNode == null)
            continue;

         string rawTitle = WebUtility.HtmlDecode(WebUtility.HtmlDecode(titleNode.InnerText.Trim()));
         string sourceId = titleNode.GetAttributeValue("href", "").Replace("/view/", "");
         MediaBase media;

         if (IsVideoType(mediaType)) {
            VideoMediaInfo mediaInfo = _mediaInfoParserService.ParseMediaTitle(rawTitle, mediaType);
            // Check if it's a movie
            if (mediaInfo.Season is null && mediaInfo.Episode is null) {
               media = new MovieMedia {
                  SourceId = sourceId,
                  SourceName = Name,
                  Title = mediaInfo.Title,
                  Year = mediaInfo.Year,
                  Quality = mediaInfo.Quality,
                  ReleaseType = mediaInfo.ReleaseType,
                  Codec = mediaInfo.Codec,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList(),
                  Size = sizeNode.InnerText.Trim(),
                  Links = [
                     MediaLink.CreateTorrent(magnetNode.GetAttributeValue("href", ""), TorrentLinkType.Magnet),
                     MediaLink.CreateTorrent(torrentNode.GetAttributeValue("href", ""), TorrentLinkType.TorrentFile)
                  ]
               };
            } else {
               media = new EpisodeMedia {
                  SourceId = sourceId,
                  SourceName = Name,
                  Title = mediaInfo.Title, // Use parsed title
                  Year = mediaInfo.Year,
                  Quality = mediaInfo.Quality,
                  ReleaseType = mediaInfo.ReleaseType,
                  Codec = mediaInfo.Codec,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList(),
                  ParentType = mediaType,
                  SeasonNumber = (mediaInfo.Season.HasValue && mediaInfo.Season.Value > 0) ? mediaInfo.Season.Value : 1,
                  EpisodeNumber = mediaInfo.Episode,
                  Size = sizeNode.InnerText.Trim(),
                  Links = [
                     MediaLink.CreateTorrent(magnetNode.GetAttributeValue("href", ""), TorrentLinkType.Magnet),
                     MediaLink.CreateTorrent(torrentNode.GetAttributeValue("href", ""), TorrentLinkType.TorrentFile)
                   ]
               };
            }
         } else {
            // For non-video types, create a generic MediaBase or more specific non-video type
            throw new NotImplementedException();
         }
         results.Add(media);
      }

      return results;
   }

   private string MapMediaTypeToCategorie(MediaType mediaType) {
      // TODO: Implement actual mapping for Nyaa categories
      return "";
   }

   public Task<MediaBase> GetMediaDetailsAsync(MediaBase media) {
      // Pour Nyaa, on a déjà les infos (magnets) dans la recherche.
      return Task.FromResult(media);
   }
}

