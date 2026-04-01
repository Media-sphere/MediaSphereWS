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
using System.Reflection;

namespace NyaaSourcePlugin;

public class Nyaa(IHttpService http, IVideoMediaInfoParserService mediaInfoParserService) : ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<NyaaConfig> {
   private readonly IHttpService _http = http;
   private readonly IVideoMediaInfoParserService _mediaInfoParserService = mediaInfoParserService;

   public string Name => "Nyaa.si";
   public string? Description => GetType().Assembly.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description;
   public string Version => GetType().Assembly.GetName().Version?.ToString() ?? "1.0.0";
   public bool IsReady => true;
   public NyaaConfig Config { get; set; } = new NyaaConfig();
   public bool CanGetLatests(MediaType mediaType) => true;
   public bool CanSearch(MediaType mediaType) => true;

   public IEnumerable<MediaType> GetSupportedMediaTypes() {
      yield return MediaType.Anime;
      yield return MediaType.Music;
      yield return MediaType.Video;
      yield return MediaType.Software;
   }

   public Task InitializeAsync() {
      return Task.CompletedTask;
   }

   public async Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      string url = string.IsNullOrWhiteSpace(Config.User) ?
        "https://nyaa.si/?f=0&c=1_3" : $"https://nyaa.si/user/{Config.User}?f=0&c=1_3";
      string html = await _http.GetStringAsync(url);
      return ProcessResult(html, type);
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      // Récupération de la page
      // TODO : Mapping des type de media sur le filtre de recherche
      string url = string.IsNullOrWhiteSpace(Config.User) ?
       "https://nyaa.si/?f=0&c=1_3" : $"https://nyaa.si/user/{Config.User}?f=0&c=1_3&q={Uri.EscapeDataString(query)}";
      string html = await _http.GetStringAsync(url);
      return ProcessResult(html, type, limit);
   }

   private bool IsVideoType(MediaType mediaType) {
      return mediaType == MediaType.Anime || mediaType == MediaType.Video || mediaType == MediaType.Episode;
   }

   private List<MediaBase> ProcessResult(string htmlPage, MediaType mediaType, int limit = 20) {
      HtmlDocument doc = HtmlHelper.LoadDocument(htmlPage);
      HtmlNodeCollection rows = doc.DocumentNode.SelectNodes("//table[contains(@class,'torrent-list')]/tbody/tr");

      if (rows == null)
         return [];

      limit = 100;

      List<MediaBase> results = [];
      foreach (var row in rows.Take(limit)) {
         // Title is in the 2nd td, in an 'a' tag that is not for comments
         HtmlNode titleNode = row.SelectSingleNode(".//td[2]/a[not(contains(@class, 'comments'))]");

         // Links for magnet and torrent file
         HtmlNode magnetNode = row.SelectSingleNode(".//a[contains(@href,'magnet')]");
         HtmlNode torrentNode = row.SelectSingleNode(".//a[contains(@href,'.torrent')]");

         // Size is in the 4th td
         HtmlNode sizeNode = row.SelectSingleNode(".//td[4]");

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
                  Codec = mediaInfo.Codec,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList(),
                  Links = [
                     new MediaLink {
                        Url = magnetNode.GetAttributeValue("href", ""),
                        Protocol = LinkProtocol.Torrent,
                        TorrentType = TorrentLinkType.Magnet,
                        Size = sizeNode.InnerText.Trim()
                     },
                     new MediaLink {
                        Url = torrentNode.GetAttributeValue("href", ""),
                        Protocol = LinkProtocol.Torrent,
                        TorrentType = TorrentLinkType.TorrentFile,
                        Size = sizeNode.InnerText.Trim()
                     }
                  ]
               };
            } else {
               media = new EpisodeMedia {
                  SourceId = sourceId,
                  SourceName = Name,
                  Title = mediaInfo.Title, // Use parsed title
                  Year = mediaInfo.Year,
                  Quality = mediaInfo.Quality,
                  Codec = mediaInfo.Codec,
                  AudioLanguages = mediaInfo.AudioLanguages.ToList(),
                  Subtitles = mediaInfo.Subtitles.ToList(),
                  SeasonNumber = mediaInfo.Season ?? 0,
                  EpisodeNumber = mediaInfo.Episode ?? 0,
                  Links = [
                     new MediaLink {
                        Url = magnetNode.GetAttributeValue("href", ""),
                        Protocol = LinkProtocol.Torrent,
                        TorrentType = TorrentLinkType.Magnet,
                        Size = sizeNode.InnerText.Trim()
                     },
                     new MediaLink {
                        Url = torrentNode.GetAttributeValue("href", ""),
                        Protocol = LinkProtocol.Torrent,
                        TorrentType = TorrentLinkType.TorrentFile,
                        Size = sizeNode.InnerText.Trim()
                     }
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

   public Task<IEnumerable<MediaBase>> GetMediaDetailsAsync(MediaBase media) {
      // Pour Nyaa, on a déjà les infos (magnets) dans la recherche.
      return Task.FromResult<IEnumerable<MediaBase>>([media]);
   }
}

