using HtmlAgilityPack;
using MediaSphereCore.Helpers;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;

namespace NyaaSourcePlugin;
public class NyaaSource(IHttpService http) : ISourcePlugin {

   private readonly IHttpService _http = http;

   public string Name => "Nyaa.si";
   public bool IsReady => true;

   public IEnumerable<MediaType> GetSupportedMediaTypes() {
      yield return MediaType.Anime;
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      string url = $"https://nyaa.si/?f=0&c=1_3&q={Uri.EscapeDataString(query)}";
      string html = await _http.GetStringAsync(url);

      HtmlDocument doc = HtmlHelper.LoadDocument(html);
      HtmlNodeCollection rows = doc.DocumentNode.SelectNodes("//table[contains(@class,'torrent-list')]/tbody/tr");

      if (rows == null)
         return [];

      var results = new List<MediaBase>();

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
}
