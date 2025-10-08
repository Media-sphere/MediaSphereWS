using MediaSphereCore.Helpers;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;

namespace NyaaSourcePlugin;
public class NyaaSourcePlugin(IHttpService http) : ISourcePlugin {

   private readonly IHttpService _http = http;

   public string Name => "Nyaa.si";

   public IEnumerable<MediaType> GetSupportedMediaTypes() {
      yield return MediaType.Anime;
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      var url = $"https://nyaa.si/?f=0&c=1_3&q={Uri.EscapeDataString(query)}";
      var html = await _http.GetStringAsync(url);

      var doc = HtmlHelper.LoadDocument(html);
      var rows = doc.DocumentNode.SelectNodes("//table[contains(@class,'torrent-list')]/tbody/tr");

      if (rows == null)
         return [];

      var results = new List<MediaBase>();

      foreach (var row in rows.Take(limit)) {
         var titleNode = row.SelectSingleNode(".//a[@class='torrent-name']");
         var magnetNode = row.SelectSingleNode(".//a[contains(@href,'magnet')]");
         var torrentNode = row.SelectSingleNode(".//a[contains(@href,'.torrent')]");

         if (titleNode == null || magnetNode == null)
            continue;

         var media = new EpisodeMedia {
            SourceId = titleNode.GetAttributeValue("href", "").Replace("/view/", ""),
            SourceName = Name,
            Title = titleNode.InnerText.Trim(),
            Quality = QualityLevel.Unknown,
            AudioLanguages = [Language.VO],
            Subtitles = [SubtitleLanguage.French],
            Links = [
               new MediaLink { 
                  Url = magnetNode.GetAttributeValue("href", ""), 
                  Protocol = LinkProtocol.Torrent,
                  TorrentType = TorrentLinkType.Magnet },
               new MediaLink { 
                  Url = torrentNode.GetAttributeValue("href", ""), 
                  Protocol = LinkProtocol.Torrent, 
                  TorrentType = TorrentLinkType.TorrentFile }
            ]
         };

         results.Add(media);
      }

      return results;
   }
}
