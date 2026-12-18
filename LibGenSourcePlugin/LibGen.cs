using HtmlAgilityPack;
using MediaSphereCore.Enums;
using MediaSphereCore.Helpers;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text.Json;

namespace LibGenSourcePlugin;

public class LibGen(ILogger<LibGen> logger, IHttpService http)
   : PluginBase, ISourcePlugin, IConfigurablePlugin<LibGenConfig> {

   private readonly ILogger<LibGen> _logger = logger;
   private readonly IHttpService _http = http;

   public LibGenConfig Config { get; set; } = new LibGenConfig();

   public IEnumerable<MediaType> GetSupportedMediaTypes() {
      yield return MediaType.Book;
   }

   public bool CanSearch(MediaType mediaType) => mediaType == MediaType.Book;

   public bool CanGetLatests(MediaType mediaType) => mediaType == MediaType.Book;

   public async Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      if (type != MediaType.Book) return [];

      string baseUrl = GetNormalizedBaseUrl();
      string topicsQuery = BuildTopicsQuery(subcatorie);
      var selectedLanguages = GetSelectedLanguages();

      if (selectedLanguages.Count == 0) {
         string url = $"{baseUrl}index.php?req=fmode:last&{topicsQuery}&res=25&covers=on&filesuns=all";
         string? html = await TryGetStringWithRetryAsync(url, "latest books");
         return string.IsNullOrWhiteSpace(html) ? [] : ParseSearchTable(html, baseUrl, limit: 25);
      }

      var tasks = selectedLanguages.Select(async lang => {
         string url = $"{baseUrl}index.php?req={Uri.EscapeDataString($"lang:{lang.IsoCode}")}&gmode=on&order=time_added&ordermode=desc&{topicsQuery}&res=25&covers=on&filesuns=all";
         string? html = await TryGetStringWithRetryAsync(url, $"latest books ({lang.Name})");
         if (string.IsNullOrWhiteSpace(html)) return new List<BookMedia>();
         return FilterByAllowedLanguages(ParseSearchTable(html, baseUrl, limit: 25), [lang.Name]);
      });

      var batches = await Task.WhenAll(tasks);
      return MergeBookBatches(batches, limit: 25);
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      if (type != MediaType.Book || string.IsNullOrWhiteSpace(query)) return [];

      string baseUrl = GetNormalizedBaseUrl();
      string topicsQuery = BuildTopicsQuery(null);
      int pageSize = limit <= 25 ? 25 : limit <= 50 ? 50 : 100;
      string trimmedQuery = query.Trim();
      var selectedLanguages = GetSelectedLanguages();

      if (selectedLanguages.Count == 0) {
         string url = $"{baseUrl}index.php?req={Uri.EscapeDataString(trimmedQuery)}" +
                      $"&columns%5B%5D=t&columns%5B%5D=a" +
                      $"&objects%5B%5D=f&objects%5B%5D=e" +
                      $"&{topicsQuery}&res={pageSize}&covers=on&filesuns=all";

         string? html = await TryGetStringWithRetryAsync(url, $"search '{trimmedQuery}'");
         return string.IsNullOrWhiteSpace(html) ? [] : ParseSearchTable(html, baseUrl, limit);
      }

      var tasks = selectedLanguages.Select(async lang => {
         string effectiveQuery = $"{trimmedQuery} lang:{lang.IsoCode}";
         string url = $"{baseUrl}index.php?req={Uri.EscapeDataString(effectiveQuery)}&gmode=on" +
                      $"&columns%5B%5D=t&columns%5B%5D=a" +
                      $"&objects%5B%5D=f&objects%5B%5D=e" +
                      $"&{topicsQuery}&res={pageSize}&covers=on&filesuns=all";

         string? html = await TryGetStringWithRetryAsync(url, $"search '{trimmedQuery}' ({lang.Name})");
         if (string.IsNullOrWhiteSpace(html)) return new List<BookMedia>();
         return FilterByAllowedLanguages(ParseSearchTable(html, baseUrl, limit), [lang.Name]);
      });

      var batches = await Task.WhenAll(tasks);
      return MergeBookBatches(batches, limit);
   }

   private List<(string IsoCode, string Name)> GetSelectedLanguages() {
      List<(string IsoCode, string Name)> languages = [];
      if (Config.IncludeFrench) languages.Add(("fre", "French"));
      if (Config.IncludeEnglish) languages.Add(("eng", "English"));
      return languages;
   }

   internal static List<BookMedia> FilterByAllowedLanguages(IEnumerable<BookMedia> books, IReadOnlyCollection<string> allowedLanguageNames) {
      if (allowedLanguageNames.Count == 0) return books.ToList();
      return books.Where(b =>
         !string.IsNullOrWhiteSpace(b.Language) &&
         allowedLanguageNames.Any(lang => b.Language.Contains(lang, StringComparison.OrdinalIgnoreCase))
      ).ToList();
   }

   private static List<BookMedia> MergeBookBatches(List<BookMedia>[] batches, int limit) {
      List<BookMedia> merged = [];
      HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

      int maxCount = batches.Length > 0 ? batches.Max(b => b.Count) : 0;
      for (int i = 0; i < maxCount && merged.Count < limit; i++) {
         foreach (var batch in batches) {
            if (i >= batch.Count) continue;
            var book = batch[i];
            if (seen.Add(book.SourceId)) {
               merged.Add(book);
               if (merged.Count >= limit) break;
            }
         }
      }

      return merged;
   }

   public async Task<MediaBase> GetMediaDetailsAsync(MediaBase media) {
      if (media is not BookMedia book) return media;

      string baseUrl = GetNormalizedBaseUrl();
      string? md5 = book.Metadata.TryGetValue("Md5", out string? metaMd5) && !string.IsNullOrWhiteSpace(metaMd5)
         ? metaMd5
         : book.SourceId;
      book.Metadata.TryGetValue("EditionId", out string? editionId);

      // 1. Enrich metadata via LibGen JSON API (description, ISBN, language, edition...)
      if (!string.IsNullOrWhiteSpace(editionId)) {
         string jsonUrl = $"{baseUrl}json.php?object=e&ids={Uri.EscapeDataString(editionId)}&fields=*&addkeys=101,505,996";
         string? json = await TryGetStringWithRetryAsync(jsonUrl, $"edition {editionId}");
         if (!string.IsNullOrWhiteSpace(json)) {
            try {
               ApplyEditionJson(book, json, editionId);
            } catch (JsonException ex) {
               _logger.LogWarning("LibGen returned invalid JSON for edition {EditionId}: {Message}", editionId, ex.Message);
            }
         }
      }

      // 2. Fetch direct download link from ads.php
      if (!string.IsNullOrWhiteSpace(md5)) {
         string adsUrl = $"{baseUrl}ads.php?md5={Uri.EscapeDataString(md5)}";
         string? adsHtml = await TryGetStringWithRetryAsync(adsUrl, $"MD5 {md5}");
         if (!string.IsNullOrWhiteSpace(adsHtml)) {
            ApplyAdsPage(book, adsHtml, baseUrl);
         }
      }

      return book;
   }

   // TODO: Déplacer cette logique de résilience HTTP (retry sur 5xx / 429 / timeout + logs propres)
   // directement dans IHttpService / DefaultHttpService (Core/serveur) afin que tous les plugins
   // bénéficient d'un service HTTP résilient par défaut sans avoir à le réimplémenter.
   private async Task<string?> TryGetStringWithRetryAsync(string url, string context, int maxAttempts = 2) {
      for (int attempt = 1; attempt <= maxAttempts; attempt++) {
         try {
            return await _http.GetStringAsync(url);
         } catch (HttpRequestException ex) {
            bool isTransient = ex.StatusCode is null
               or HttpStatusCode.InternalServerError
               or HttpStatusCode.BadGateway
               or HttpStatusCode.ServiceUnavailable
               or HttpStatusCode.GatewayTimeout
               or HttpStatusCode.TooManyRequests;

            if (isTransient && attempt < maxAttempts) {
               await Task.Delay(500 * attempt);
               continue;
            }

            _logger.LogWarning("LibGen HTTP error ({StatusCode}) while fetching {Context}.",
               ex.StatusCode is { } code ? ((int)code).ToString() : "NetworkError",
               context);
            return null;
         } catch (TaskCanceledException) {
            if (attempt < maxAttempts) {
               await Task.Delay(500 * attempt);
               continue;
            }

            _logger.LogWarning("LibGen request timed out while fetching {Context}.", context);
            return null;
         } catch (Exception ex) {
            _logger.LogWarning("LibGen unexpected error while fetching {Context}: {Message}", context, ex.Message);
            return null;
         }
      }

      return null;
   }

   private string GetNormalizedBaseUrl() {
      string url = string.IsNullOrWhiteSpace(Config.BaseUrl) ? "https://libgen.li/" : Config.BaseUrl.Trim();
      return url.EndsWith('/') ? url : url + "/";
   }

   private string BuildTopicsQuery(string? subcatorie) {
      List<string> topics = [];
      if (!string.IsNullOrWhiteSpace(subcatorie)) {
         topics.Add(subcatorie.Trim());
      } else {
         if (Config.IncludeNonFiction) topics.Add("l");
         if (Config.IncludeFiction) topics.Add("f");
         if (Config.IncludeComics) topics.Add("c");
         if (Config.IncludeMagazines) topics.Add("m");
         if (Config.IncludeArticles) topics.Add("a");
         if (Config.IncludeStandards) topics.Add("s");
         if (topics.Count == 0) topics.AddRange(["l", "f"]);
      }

      return string.Join("&", topics.Select(t => $"topics%5B%5D={Uri.EscapeDataString(t)}"));
   }

   internal List<BookMedia> ParseSearchTable(string html, string baseUrl, int limit = 20) {
      HtmlDocument doc = HtmlHelper.LoadDocument(html);
      HtmlNodeCollection? rows = doc.DocumentNode.SelectNodes("//table[@id='tablelibgen']/tbody/tr");
      if (rows is null || rows.Count == 0) return [];

      List<BookMedia> results = [];

      foreach (HtmlNode row in rows) {
         if (results.Count >= limit) break;

         HtmlNodeCollection? cells = row.SelectNodes("./td");
         if (cells is null || cells.Count < 10) continue;

         // Cell 0: Cover & edition link (upgrade _small thumbnail to full-res cover)
         HtmlNode? coverImg = cells[0].SelectSingleNode(".//img[@src]");
         string? coverUrl = LibGenParsingHelper.UpgradeCoverUrl(
            LibGenParsingHelper.ResolveUrl(baseUrl, coverImg?.GetAttributeValue("src", "")));

         // Cell 1: Series, Title, ISBN, Edition link
         HtmlNode? seriesNode = cells[1].SelectSingleNode("./b");
         string? series = LibGenParsingHelper.CleanText(seriesNode?.InnerText);

         HtmlNode? titleLink = cells[1].SelectSingleNode(".//a[contains(@href, 'edition.php')]");
         string? title = LibGenParsingHelper.CleanText(titleLink?.InnerText);
         if (string.IsNullOrWhiteSpace(title)) continue;

         string editionHref = titleLink?.GetAttributeValue("href", "") ?? "";
         string? editionId = LibGenParsingHelper.ExtractQueryParam(editionHref, "id");

         HtmlNode? isbnNode = cells[1].SelectSingleNode(".//font[@color='green']");
         string? isbn = LibGenParsingHelper.PickBestIsbn(LibGenParsingHelper.CleanText(isbnNode?.InnerText));

         // Cell 2: Author(s)
         string? author = LibGenParsingHelper.CleanText(cells[2].InnerText)?.TrimEnd(',', ' ');
         if (string.IsNullOrWhiteSpace(author)) author = null;

         // Cell 3-8: Publisher, Year, Language, Pages, Size, Extension
         string? publisher = LibGenParsingHelper.CleanText(cells[3].InnerText);
         int? year = LibGenParsingHelper.ParseYear(LibGenParsingHelper.CleanText(cells[4].InnerText));
         string? language = LibGenParsingHelper.CleanText(cells[5].InnerText);
         int? pages = LibGenParsingHelper.ParsePositiveInt(LibGenParsingHelper.CleanText(cells[6].InnerText));
         string? size = LibGenParsingHelper.CleanText(cells[7].InnerText);
         string? rawFormat = LibGenParsingHelper.CleanText(cells[8].InnerText)?.ToLowerInvariant();
         BookFormat format = BookFormatHelper.Parse(rawFormat);

         // Cell 9: Mirrors -> extract MD5 from ads.php?md5=...
         HtmlNode? adsLink = cells[9].SelectSingleNode(".//a[contains(@href, 'ads.php?md5=')]");
         string? md5 = LibGenParsingHelper.ExtractQueryParam(adsLink?.GetAttributeValue("href", "") ?? "", "md5")
                       ?? LibGenParsingHelper.ExtractMd5(coverUrl);

         if (string.IsNullOrWhiteSpace(md5) && string.IsNullOrWhiteSpace(editionId)) continue;

         var metadata = new Dictionary<string, string>();
         if (!string.IsNullOrWhiteSpace(md5)) metadata["Md5"] = md5;
         if (!string.IsNullOrWhiteSpace(editionId)) metadata["EditionId"] = editionId;

         results.Add(new BookMedia {
            SourceId = !string.IsNullOrWhiteSpace(md5) ? md5 : editionId!,
            SourceName = Name,
            Title = title,
            Author = author,
            Publisher = publisher,
            Year = year,
            Language = language,
            Pages = pages,
            Size = size,
            Format = format,
            RawFormat = rawFormat,
            Isbn = isbn,
            Series = series,
            Image = coverUrl,
            Metadata = metadata
         });
      }

      return results;
   }

   internal static void ApplyEditionJson(BookMedia book, string json, string editionId) {
      if (string.IsNullOrWhiteSpace(json)) return;

      using JsonDocument doc = JsonDocument.Parse(json);
      if (doc.RootElement.ValueKind != JsonValueKind.Object) return;

      if (!doc.RootElement.TryGetProperty(editionId, out JsonElement edition)) {
         using var enumerator = doc.RootElement.EnumerateObject();
         if (!enumerator.MoveNext()) return;
         edition = enumerator.Current.Value;
      }

      if (edition.ValueKind != JsonValueKind.Object) return;

      if (string.IsNullOrWhiteSpace(book.Series))
         book.Series = LibGenParsingHelper.GetJsonString(edition, "series_name");

      if (string.IsNullOrWhiteSpace(book.Author))
         book.Author = LibGenParsingHelper.GetJsonString(edition, "author");

      if (string.IsNullOrWhiteSpace(book.Publisher))
         book.Publisher = LibGenParsingHelper.GetJsonString(edition, "publisher");

      if (string.IsNullOrWhiteSpace(book.Edition))
         book.Edition = LibGenParsingHelper.GetJsonString(edition, "edition");

      if (!book.Year.HasValue)
         book.Year = LibGenParsingHelper.ParseYear(LibGenParsingHelper.GetJsonString(edition, "year"));

      if (!book.Pages.HasValue)
         book.Pages = LibGenParsingHelper.ParsePositiveInt(LibGenParsingHelper.GetJsonString(edition, "pages"));

      // Additional keys (add subarray): 101 = Language, 505 = ISBN, 996 = Description
      if (edition.TryGetProperty("add", out JsonElement addElement) && addElement.ValueKind == JsonValueKind.Object) {
         List<string> isbns = [];
         foreach (JsonProperty entry in addElement.EnumerateObject()) {
            if (entry.Value.ValueKind != JsonValueKind.Object) continue;
            string? key = LibGenParsingHelper.GetJsonString(entry.Value, "key");
            string? value = LibGenParsingHelper.GetJsonString(entry.Value, "value");
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value)) continue;

            switch (key) {
               case "996":
                  if (string.IsNullOrWhiteSpace(book.Description)) {
                     book.Description = LibGenParsingHelper.StripHtml(value);
                  }
                  break;
               case "505":
                  isbns.Add(value);
                  break;
               case "101":
                  if (string.IsNullOrWhiteSpace(book.Language)) {
                     book.Language = LibGenParsingHelper.MapIsoLanguage(value);
                  }
                  break;
            }
         }

         if (string.IsNullOrWhiteSpace(book.Isbn) && isbns.Count > 0) {
            book.Isbn = LibGenParsingHelper.PickBestIsbn(string.Join("; ", isbns));
         }
      }
   }

   internal static void ApplyAdsPage(BookMedia book, string adsHtml, string baseUrl) {
      if (string.IsNullOrWhiteSpace(adsHtml)) return;

      HtmlDocument doc = HtmlHelper.LoadDocument(adsHtml);

      // Extract direct download link (get.php?md5=...&key=...)
      HtmlNode? getLinkNode = doc.DocumentNode.SelectSingleNode("//a[contains(@href, 'get.php')]");
      if (getLinkNode is not null) {
         string? rawHref = WebUtility.HtmlDecode(getLinkNode.GetAttributeValue("href", ""));
         string? fullUrl = LibGenParsingHelper.ResolveUrl(baseUrl, rawHref);
         if (!string.IsNullOrWhiteSpace(fullUrl) && !book.Links.Any(l => l.Url == fullUrl)) {
            book.Links.Add(MediaLink.CreateDirect(fullUrl, DirectLinkType.Raw));
         }
      }
   }
}
