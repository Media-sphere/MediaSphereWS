using HtmlAgilityPack;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using System.Net;

namespace WawacitySourcePlugin.Handlers;

internal static class WawacityHtmlHelper {
   public static HtmlNodeCollection? GetBlocks(HtmlDocument doc) =>
      doc.DocumentNode.SelectNodes(".//*[contains(concat(' ',normalize-space(@class),' '),' wa-sub-block ')][contains(concat(' ',normalize-space(@class),' '),' wa-post-detail-item ')]");

   public static int GetTotalPages(HtmlDocument doc) {
      HtmlNode? paginationUl = doc.DocumentNode.SelectSingleNode(".//ul[normalize-space(@class)='pagination']");
      if (paginationUl == null) return 1;

      HtmlNodeCollection? aNodes = paginationUl.SelectNodes(".//a");
      if (aNodes != null && aNodes.Count >= 3) {
         string text = WebUtility.HtmlDecode(aNodes[^2].InnerText.Trim());
         if (int.TryParse(text, out int pages) && pages > 0) {
            return pages;
         }
      }
      return 1;
   }

   public static bool TryExtractBlockHeader(
      HtmlNode block,
      string baseUrl,
      out string rawTitle,
      out string sourceId,
      out string imageUrl) {
      rawTitle = string.Empty;
      sourceId = string.Empty;
      imageUrl = string.Empty;

      HtmlNode? titleNode = block.SelectSingleNode(".//*[contains(concat(' ',normalize-space(@class),' '),' wa-sub-block-title ')]/a");
      HtmlNode? imageNode = block.SelectSingleNode(".//img");
      if (titleNode == null || imageNode == null) return false;

      rawTitle = WebUtility.HtmlDecode(WebUtility.HtmlDecode(titleNode.InnerText.Trim()));
      sourceId = (titleNode.Attributes["href"]?.Value ?? string.Empty).TrimStart('/');
      imageUrl = $"{baseUrl.TrimEnd('/')}/{imageNode.Attributes["src"]?.Value?.TrimStart('/')}";
      return true;
   }

   public static void ExtractCommonDetails(HtmlDocument doc, MediaBase media, string baseUrl) {
      HtmlNode? pNode = doc.DocumentNode.SelectSingleNode("//div[contains(concat(' ', @class, ' '), ' wa-sub-block ')]//p");
      if (pNode != null) {
         media.Description = WebUtility.HtmlDecode(pNode.InnerText.Trim());
      }

      HtmlNode? yearNode = doc.DocumentNode.SelectSingleNode("//ul[contains(@class,'detail-list')]//li[contains(.,'Année')]/b");
      if (yearNode != null && int.TryParse(yearNode.InnerText.Trim(), out int y) && y >= 1900 && y <= 2100) {
         media.Year = y;
      }

      HtmlNode? imgNode = doc.DocumentNode.SelectSingleNode("//*[@id='detail-page']//img[contains(@class,'img-responsive')]");
      if (imgNode != null) {
         string detailImg = $"{baseUrl.TrimEnd('/')}/{imgNode.GetAttributeValue("src", "").TrimStart('/')}";
         if (!string.IsNullOrEmpty(detailImg)) {
            media.Image = detailImg;
         }
      }
   }

   public static void ParseStandardDdlLinks(HtmlDocument doc, MediaBase media) {
      HtmlNode? ddlTable = doc.DocumentNode.SelectSingleNode("//table[@id='DDLLinks']");
      if (ddlTable == null) return;

      var linkRows = ddlTable.SelectNodes(".//*[contains(@class,'link-row')]");
      HtmlNode? sizeNode = linkRows?.FirstOrDefault()?.SelectSingleNode(".//td[3]");
      if (sizeNode != null) {
         string size = WebUtility.HtmlDecode(sizeNode.InnerText.Trim()).Replace('\u00A0', ' ').Trim();
         if (!string.IsNullOrEmpty(size)) {
            media.Size = size;
         }
      }
      media.Links = ParseLinks(linkRows);
   }

   public static List<MediaLink> ParseLinks(HtmlNodeCollection? linkRows) {
      if (linkRows is null) return [];
      List<MediaLink> results = [];
      foreach (HtmlNode row in linkRows) {
         HtmlNode? linkNode = row.SelectSingleNode(".//a");
         string href = linkNode?.GetAttributeValue("href", "") ?? "";
         if (string.IsNullOrWhiteSpace(href)) continue;

         HtmlNode? bNode = linkNode?.SelectSingleNode(".//b");
         string label = WebUtility.HtmlDecode(bNode?.InnerText ?? linkNode?.InnerText ?? "").Trim();
         if (IsPartLink(label)) continue;

         results.Add(MediaLink.CreateDirect(href, DirectLinkType.Hoster));
      }
      results.Reverse();
      return results;
   }

   public static bool IsPartLink(string? label) =>
      !string.IsNullOrWhiteSpace(label) && WawacityRegex.PartLink().IsMatch(label);

   public static bool TryExtractSeasonNumber(string? text, out int seasonNumber) {
      seasonNumber = 0;
      if (string.IsNullOrWhiteSpace(text)) return false;
      var match = WawacityRegex.Season().Match(text);
      return match.Success && int.TryParse(match.Groups[1].Value, out seasonNumber);
   }

   public static bool TryExtractEpisodeNumber(string? text, out int episodeNumber) {
      episodeNumber = 0;
      if (string.IsNullOrWhiteSpace(text)) return false;
      var match = WawacityRegex.Episode().Match(text);
      return match.Success && int.TryParse(match.Groups[1].Value, out episodeNumber);
   }
}
