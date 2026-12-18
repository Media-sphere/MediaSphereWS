using HtmlAgilityPack;
using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using System.Net;

namespace WawacitySourcePlugin.Handlers;

internal sealed class WawacityBookHandler(Func<WawacityConfig> getConfig) : IWawacityMediaHandler {
   private readonly Func<WawacityConfig> _getConfig = getConfig;

   public bool CanHandle(MediaType type) => type == MediaType.Book;

   public string BuildLatestsUrl(string baseUrl, MediaType type, string? subCategory) =>
      $"{baseUrl}?p=ebooks{GetCategoryQueryParam(subCategory)}";

   public string BuildSearchUrl(string baseUrl, string query, MediaType type, int page) =>
      $"{baseUrl}?search={Uri.EscapeDataString(query)}&p=ebooks{GetCategoryQueryParam(null)}&page={page}";

   public MediaBase? ParseListBlock(HtmlNode block, MediaType type, string baseUrl, string sourceName) {
      if (!WawacityHtmlHelper.TryExtractBlockHeader(block, baseUrl, out string rawTitle, out string sourceId, out string imageUrl)) {
         return null;
      }

      // Nettoyer "[Livres]", "[BD]", etc. en fin de titre
      string cleaned = WawacityRegex.EbookCategorySuffix().Replace(rawTitle, "").Trim();

      // Extraire l'année éventuelle "(2025)" en fin de titre
      int? year = null;
      var yearMatch = WawacityRegex.TrailingYear().Match(cleaned);
      if (yearMatch.Success && int.TryParse(yearMatch.Groups[1].Value, out int y) && y >= 1800 && y <= 2100) {
         year = y;
         cleaned = cleaned[..yearMatch.Index].Trim();
      }

      // Séparer "Titre - Auteur" si présent
      string title = cleaned;
      string? author = null;
      int dashIdx = cleaned.LastIndexOf(" - ", StringComparison.Ordinal);
      if (dashIdx > 0 && dashIdx < cleaned.Length - 3) {
         title = cleaned[..dashIdx].Trim();
         author = cleaned[(dashIdx + 3)..].Trim();
      }

      string? publisher = ExtractListItemValue(block, "Editeur");
      int? pages = int.TryParse(ExtractListItemValue(block, "Nombre de pages"), out int p) && p > 0 ? p : null;

      HtmlNode? pNode = block.SelectSingleNode(".//div[contains(@class,'col-md-10')]/p");
      string? description = pNode != null ? WebUtility.HtmlDecode(pNode.InnerText.Trim()) : null;
      if (string.IsNullOrWhiteSpace(description)) description = null;

      return new BookMedia {
         SourceId = sourceId,
         SourceName = sourceName,
         Title = title,
         Author = author,
         Publisher = publisher,
         Year = year,
         Pages = pages,
         Language = "French",
         Description = description,
         Image = imageUrl
      };
   }

   public void EnrichDetails(HtmlDocument doc, MediaBase media, string baseUrl) {
      if (media is BookMedia book) {
         HtmlNode? detailList = doc.DocumentNode.SelectSingleNode("//ul[contains(@class,'detail-list')]");
         if (detailList != null) {
            if (string.IsNullOrWhiteSpace(book.Publisher)) {
               book.Publisher = ExtractListItemValue(detailList, "Editeur");
            }
            if (!book.Pages.HasValue && int.TryParse(ExtractListItemValue(detailList, "Nombre de pages"), out int p) && p > 0) {
               book.Pages = p;
            }
         }
      }

      WawacityHtmlHelper.ExtractCommonDetails(doc, media, baseUrl);
      WawacityHtmlHelper.ParseStandardDdlLinks(doc, media);
   }

   private string GetCategoryQueryParam(string? subCategory) {
      if (!string.IsNullOrWhiteSpace(subCategory)) {
         return $"&s={Uri.EscapeDataString(subCategory.Trim())}";
      }
      return _getConfig().EbookCategory is { } category
         ? $"&s={category.ToString().ToLowerInvariant()}"
         : string.Empty;
   }

   private static string? ExtractListItemValue(HtmlNode container, string labelPrefix) {
      HtmlNode? li = container.SelectSingleNode($".//li[span[contains(.,'{labelPrefix}')]]/b");
      if (li == null) return null;
      string val = WebUtility.HtmlDecode(li.InnerText).Trim();
      return string.IsNullOrWhiteSpace(val) ? null : val;
   }
}
