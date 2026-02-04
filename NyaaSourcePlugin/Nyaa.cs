using HtmlAgilityPack;
using MediaSphereCore.Helpers;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;

namespace NyaaSourcePlugin;
public class Nyaa(IHttpService http, IPluginService pluginService) : ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<NyaaConfig> {
   private readonly IHttpService _http = http;
   private readonly IPluginService _pluginService = pluginService;

   public string Name => "Nyaa.si";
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
      _pluginService.SaveConfig(this);
      return Task.CompletedTask;
   }

   public async Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      string url = string.IsNullOrWhiteSpace(Config.User) ?
        "https://nyaa.si/?f=0&c=1_3" : $"https://nyaa.si/user/{Config.User}?f=0&c=1_3";
      string html = await _http.GetStringAsync(url);
      return ProcessResult(html);
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      // Récupération de la page
      // TODO : Mapping des type de media sur le filtre de recherche
      string url = string.IsNullOrWhiteSpace(Config.User) ?
        "https://nyaa.si/?f=0&c=1_3" : $"https://nyaa.si/user/{Config.User}?f=0&c=1_3&q={Uri.EscapeDataString(query)}";
      string html = await _http.GetStringAsync(url);
      return ProcessResult(html);
   }

   private List<MediaBase> ProcessResult(string htmlPage, int limit = 20) {
      // Analyse de la page HTML
      HtmlDocument doc = HtmlHelper.LoadDocument(htmlPage);
      HtmlNodeCollection rows = doc.DocumentNode.SelectNodes("//table[contains(@class,'torrent-list')]/tbody/tr");

      if (rows == null)
         return [];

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

         EpisodeMedia media = new EpisodeMedia {
            SourceId = titleNode.GetAttributeValue("href", "").Replace("/view/", ""),
            SourceName = Name,
            Title = titleNode.InnerText.Trim(),
            Quality = VideoQualityLevel.Unknown,
            AudioLanguages = [AudioLanguage.VO],
            Subtitles = [SubtitleLanguage.French],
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

         results.Add(media);
      }

      return results;
   }

   private string MapMediaTypeToCategorie(MediaType mediaType) {
      return "";
   }
}
