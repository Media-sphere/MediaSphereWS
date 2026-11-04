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

namespace WawacitySourcePlugin;

public class Wawacity(ILogger<Wawacity> logger, IPluginService pluginService, IHttpService http, IVideoMediaInfoParserService mediaInfoParserService) : PluginBase, ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<WawacityConfig> {
   private readonly ILogger<Wawacity> _logger = logger;
   private readonly IPluginService _pluginService = pluginService;
   private readonly IHttpService _http = http;
   private readonly IVideoMediaInfoParserService _mediaInfoParserService = mediaInfoParserService;
   public WawacityConfig Config { get; set; } = new WawacityConfig();

   private static bool TryExtractSeasonNumber(string? text, out int seasonNumber) {
      seasonNumber = 0;
      if (string.IsNullOrWhiteSpace(text)) return false;
      var match = WawacityRegex.Season().Match(text);
      return match.Success && int.TryParse(match.Groups[1].Value, out seasonNumber);
   }

   private static bool TryExtractEpisodeNumber(string? text, out int episodeNumber) {
      episodeNumber = 0;
      if (string.IsNullOrWhiteSpace(text)) return false;
      var match = WawacityRegex.Episode().Match(text);
      return match.Success && int.TryParse(match.Groups[1].Value, out episodeNumber);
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

   public async Task InitializeAsync() {
      if (string.IsNullOrWhiteSpace(Config.BaseUrl)) {
         _logger.LogWarning("Wawacity plugin is not configured. Please provide a valid domain.");
         return;
      }
      _pluginService.ScheduleRecurring(this, "DomainCheck", TimeSpan.FromHours(6), async (ct) => {
         await CheckDomainAsync(ct);
         _pluginService.SaveConfig(this);
      });
      return;
   }

   private async Task CheckDomainAsync(CancellationToken ct) {
      try {
         // Use a fresh HttpClient to bypass potential DNS caching in the shared service
         using HttpClient client = new HttpClient(new SocketsHttpHandler {
            PooledConnectionLifetime = TimeSpan.Zero // Force new connection
         }) {
            Timeout = TimeSpan.FromSeconds(30)
         };
         // Set User Agent as Wawacity blocks default/empty agents
         client.DefaultRequestHeaders.Add("User-Agent", _http.UserAgent);

         HttpResponseMessage response = await client.GetAsync(new Uri(Config.BaseUrl), ct);
         if (response.IsSuccessStatusCode) {
            string currentUrl = response.RequestMessage!.RequestUri!.ToString();
            // Normalize trailing slash
            if (!currentUrl.EndsWith('/')) currentUrl += '/';
            if (Config.BaseUrl != currentUrl) {
               _logger.LogInformation("Wawacity domain changed to : {domain}", currentUrl);
               Config.BaseUrl = currentUrl;
            }
            IsReady = true;
         } else {
            _logger.LogWarning("Wawacity check failed with status code: {StatusCode}", response.StatusCode);
            IsReady = false;
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "Unable to check Wawacity domain");
         IsReady = false;
      }
   }

   public async Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      string url = type == MediaType.Series
         ? $"{Config.BaseUrl}?p=series&s=vf-hq"
         : $"{Config.BaseUrl}?p={MapMediaTypeToFilterQueryStringKey(type)}&no-bluray";
      string html = await _http.GetStringAsync(url);
      HtmlDocument doc = HtmlHelper.LoadDocument(html);
      return ProcessResult(doc, type);
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      List<MediaBase> allResults = [];
      int effectiveLimit = limit == 20 ? 120 : limit;
      int totalPages = 1;

      for (int page = 1; page <= totalPages && allResults.Count < effectiveLimit; page++) {
         string url = $"{Config.BaseUrl}?search={query}&p={MapMediaTypeToFilterQueryStringKey(type)}&page={page}";
         try {
            string html = await _http.GetStringAsync(url);
            HtmlDocument doc = HtmlHelper.LoadDocument(html);
            List<MediaBase> pageResults = ProcessResult(doc, type, effectiveLimit - allResults.Count);

            if (!pageResults.Any()) {
               break;
            }

            if (page == 1) {
               totalPages = GetTotalPages(doc);
            }

            allResults.AddRange(pageResults);
         } catch (Exception ex) {
            _logger.LogError(ex, "Error searching Wawacity page {page} for {query}", page, query);
            break;
         }
      }
      return allResults;
   }

   private static int GetTotalPages(HtmlDocument doc) {
      HtmlNode? paginationUl = doc.DocumentNode.SelectSingleNode(".//ul[normalize-space(@class)='pagination']");
      if (paginationUl == null) return 1;

      HtmlNodeCollection? aNodes = paginationUl.SelectNodes(".//a");
      if (aNodes != null && aNodes.Count >= 3) {
         // L'avant-dernier <a> est le numéro de la dernière page disponible
         string text = WebUtility.HtmlDecode(aNodes[aNodes.Count - 2].InnerText.Trim());
         if (int.TryParse(text, out int pages) && pages > 0) {
            return pages;
         }
      }
      return 1;
   }

   private bool IsVideoType(MediaType mediaType) {
      return mediaType == MediaType.Movie || mediaType == MediaType.Series || mediaType == MediaType.Anime || mediaType == MediaType.Episode || mediaType == MediaType.Video;
   }

   private List<MediaBase> ProcessResult(HtmlDocument doc, MediaType mediaType, int limit = 20) {
      List<MediaBase> results = [];
      HtmlNodeCollection? blocks = GetBlocks(doc);
      if (blocks == null) return results;

      foreach (HtmlNode block in blocks.Take(limit)) {
         HtmlNode? titleNode = block.SelectSingleNode(".//*[contains(concat(' ',normalize-space(@class),' '),' wa-sub-block-title ')]/a");
         HtmlNode? imageNode = block.SelectSingleNode(".//img");
         HtmlNode? yearNode = (mediaType == MediaType.Series || mediaType == MediaType.Anime)
            ? (block.SelectSingleNode(".//li[5]/b") ?? block.SelectSingleNode(".//li[4]/b"))
            : block.SelectSingleNode(".//li[4]/b");

         if (titleNode == null || imageNode == null) continue;

         string rawTitle = WebUtility.HtmlDecode(WebUtility.HtmlDecode(titleNode.InnerText.Trim()));
         string rawYear = yearNode?.InnerText.Trim() ?? "0";
         string relativeUrl = titleNode.Attributes["href"]?.Value ?? string.Empty;
         string sourceId = relativeUrl.TrimStart('/');

         MediaBase media;
         if (IsVideoType(mediaType)) {
            VideoMediaInfo mediaInfo = _mediaInfoParserService.ParseMediaTitle(rawTitle, mediaType);
            int? parsedYear = null;
            if (int.TryParse(rawYear, out int y) && y >= 1900 && y <= 2100) {
               parsedYear = y;
            } else if (mediaInfo.Year.HasValue && mediaInfo.Year.Value >= 1900 && mediaInfo.Year.Value <= 2100) {
               parsedYear = mediaInfo.Year.Value;
            }
            string imageUrl = $"{Config.BaseUrl}{imageNode.Attributes["src"]?.Value?.TrimStart('/')}";

            if (mediaType == MediaType.Series) {
               var series = new SeriesMedia {
                  Title = mediaInfo.Title,
                  Year = parsedYear,
                  SourceId = sourceId,
                  Image = imageUrl,
                  SourceName = Name,
                  Quality = mediaInfo.Quality,
                  ReleaseType = mediaInfo.ReleaseType,
                  AudioLanguages = [.. mediaInfo.AudioLanguages],
                  Subtitles = [.. mediaInfo.Subtitles]
               };
               if (mediaInfo.Season.HasValue) {
                  series.Seasons.Add(new SeasonInfo {
                     Number = mediaInfo.Season.Value,
                     SourceId = sourceId,
                     Year = parsedYear,
                     Image = imageUrl
                  });
               }
               media = series;
            } else if (mediaType == MediaType.Anime) {
               var anime = new AnimeMedia {
                  Title = mediaInfo.Title,
                  Year = parsedYear,
                  SourceId = sourceId,
                  Image = imageUrl,
                  SourceName = Name,
                  Quality = mediaInfo.Quality,
                  ReleaseType = mediaInfo.ReleaseType,
                  AudioLanguages = [.. mediaInfo.AudioLanguages],
                  Subtitles = [.. mediaInfo.Subtitles]
               };
               if (mediaInfo.Season.HasValue) {
                  anime.Seasons.Add(new SeasonInfo {
                     Number = mediaInfo.Season.Value,
                     SourceId = sourceId,
                     Year = parsedYear,
                     Image = imageUrl
                  });
               }
               media = anime;
            } else {
               media = new MovieMedia {
                  Title = mediaInfo.Title,
                  Year = parsedYear,
                  SourceId = sourceId,
                  Image = imageUrl,
                  SourceName = Name,
                  Quality = mediaInfo.Quality,
                  ReleaseType = mediaInfo.ReleaseType,
                  AudioLanguages = [.. mediaInfo.AudioLanguages],
                  Subtitles = [.. mediaInfo.Subtitles]
               };
            }
         } else {
            throw new NotImplementedException();
         }

         results.Add(media);
      }
      return results;
   }

   private static HtmlNodeCollection? GetBlocks(HtmlDocument doc) {
      return doc.DocumentNode.SelectNodes(".//*[contains(concat(' ',normalize-space(@class),' '),' wa-sub-block ')][contains(concat(' ',normalize-space(@class),' '),' wa-post-detail-item ')]");
   }

   private static string MapMediaTypeToFilterQueryStringKey(MediaType mediaType) {
      return mediaType switch {
         MediaType.Movie => "films",
         MediaType.Series => "series",
         MediaType.Music => "musiques",
         MediaType.Book => "ebooks",
         MediaType.Anime => "mangas",
         MediaType.Software => "logiciels",
         MediaType.Video => "autres-videos",
         _ => ""
      };
   }

   public async Task<MediaBase> GetMediaDetailsAsync(MediaBase media) {
      string trimmedSourceId = media.SourceId.TrimStart('/');
      string url = $"{Config.BaseUrl.TrimEnd('/')}/{trimmedSourceId}";
      try {
         string html = await _http.GetStringAsync(url);
         HtmlDocument doc = HtmlHelper.LoadDocument(html);

         // 1. Titre H1 de la page pour déterminer la vraie version (qualité, langue, saison)
         HtmlNode? pageTitleNode = doc.DocumentNode.SelectSingleNode("//h1[contains(@class,'wa-block-title')]");
         if (pageTitleNode != null) {
            string rawH1 = WebUtility.HtmlDecode(pageTitleNode.InnerText).Trim();
            int sepIndex = rawH1.IndexOf('»');
            if (sepIndex >= 0 && sepIndex < rawH1.Length - 1) {
               rawH1 = rawH1[(sepIndex + 1)..].Trim();
            }
            VideoMediaInfo pageInfo = _mediaInfoParserService.ParseMediaTitle(rawH1, media.Type);
            if (media is VideoMedia vMedia) {
               if (pageInfo.Quality != VideoQualityLevel.Unknown) {
                  vMedia.Quality = pageInfo.Quality;
               }

               if (pageInfo.ReleaseType != VideoReleaseType.Unknown) vMedia.ReleaseType = pageInfo.ReleaseType;
               if (pageInfo.Codec != VideoCodec.Unknown) vMedia.Codec = pageInfo.Codec;
               if (pageInfo.AudioLanguages.Count > 0) vMedia.AudioLanguages = [.. pageInfo.AudioLanguages];
               if (pageInfo.Subtitles.Count > 0) vMedia.Subtitles = [.. pageInfo.Subtitles];
            }
         }

         // 2. Synopsis (première balise p dans la div wa-sub-block du synopsis)
         HtmlNode? pNode = doc.DocumentNode.SelectSingleNode("//div[contains(concat(' ', @class, ' '), ' wa-sub-block ')]//p");
         if (pNode != null) {
            media.Description = WebUtility.HtmlDecode(pNode.InnerText.Trim());
         }

         // 3. Image et Année de la page
         HtmlNode? yearNode = doc.DocumentNode.SelectSingleNode("//ul[contains(@class,'detail-list')]//li[contains(.,'Année')]/b");
         if (yearNode != null && int.TryParse(yearNode.InnerText.Trim(), out int y) && y >= 1900 && y <= 2100) {
            media.Year = y;
         }
         HtmlNode? imgNode = doc.DocumentNode.SelectSingleNode("//*[@id='detail-page']//img[contains(@class,'img-responsive')]");
         if (imgNode != null) {
            string detailImg = $"{Config.BaseUrl.TrimEnd('/')}/{imgNode.GetAttributeValue("src", "").TrimStart('/')}";
            if (!string.IsNullOrEmpty(detailImg)) {
               media.Image = detailImg;
            }
         }

         // 4. Table de liens / épisodes
         HtmlNode? ddlTable = doc.DocumentNode.SelectSingleNode("//table[@id='DDLLinks']");
         if (ddlTable != null) {
            if (media is SeriesMedia seriesMedia) {
               ParseSeriesEpisodes(ddlTable, seriesMedia);
            } else {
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
         }

         // 5. Extraction des variantes de qualités et des autres saisons
         ParseVariantsAndSeasons(doc, media);

         return media;
      } catch (Exception ex) {
         _logger.LogError(ex, "Error fetching details for {SourceId}", media.SourceId);
         return media;
      }
   }

   private static int GetCurrentSeasonNumber(MediaBase media, HtmlDocument doc) {
      HtmlNode? pageTitleNode = doc.DocumentNode.SelectSingleNode("//h1[contains(@class,'wa-block-title')]");
      if (pageTitleNode != null && TryExtractSeasonNumber(pageTitleNode.InnerText, out int titleSeason)) {
         return titleSeason;
      }
      if (TryExtractSeasonNumber(media.SourceId, out int urlSeason)) {
         return urlSeason;
      }
      if (media is SeriesMedia s) {
         var matching = s.Seasons.FirstOrDefault(sn => sn.SourceId == media.SourceId);
         if (matching != null && matching.Number > 0) return matching.Number;
         if (s.Seasons.Count > 0 && s.Seasons[0].Number > 0) return s.Seasons[0].Number;
      }
      return 1;
   }

   private void ParseSeriesEpisodes(HtmlNode ddlTable, SeriesMedia seriesMedia) {
      var rows = ddlTable.SelectNodes(".//tr");
      if (rows == null) return;

      int currentSeasonNum = GetCurrentSeasonNumber(seriesMedia, ddlTable.OwnerDocument);

      List<EpisodeMedia> parsedEpisodes = [];
      EpisodeMedia? currentEpisode = null;

      foreach (HtmlNode row in rows) {
         string rowClass = row.GetAttributeValue("class", "");
         if (rowClass.Contains("episode-title")) {
            string rowText = WebUtility.HtmlDecode(row.InnerText);
            if (TryExtractEpisodeNumber(rowText, out int epNum)) {
               int sNum = TryExtractSeasonNumber(rowText, out int matchedS) ? matchedS : currentSeasonNum;

               currentEpisode = new EpisodeMedia {
                  SourceId = $"{seriesMedia.SourceId}#s{sNum}e{epNum}",
                  SourceName = seriesMedia.SourceName,
                  Title = seriesMedia.Title,
                  EpisodeTitle = $"Episode {epNum}",
                  ParentType = seriesMedia.Type,
                  SeasonNumber = sNum,
                  EpisodeNumber = epNum,
                  Quality = seriesMedia.Quality,
                  ReleaseType = seriesMedia.ReleaseType,
                  AudioLanguages = [.. seriesMedia.AudioLanguages],
                  Subtitles = [.. seriesMedia.Subtitles]
               };
               parsedEpisodes.Add(currentEpisode);
            }
         } else if (rowClass.Contains("link-row") && currentEpisode != null) {
            HtmlNode? linkNode = row.SelectSingleNode(".//a");
            if (linkNode != null) {
               string href = linkNode.GetAttributeValue("href", "");
               HtmlNode? bNode = linkNode.SelectSingleNode(".//b");
               string label = WebUtility.HtmlDecode(bNode?.InnerText ?? linkNode.InnerText).Trim();
               if (!string.IsNullOrWhiteSpace(href) && !IsPartLink(label)) {
                  currentEpisode.Links.Add(new MediaLink {
                     Url = href,
                     Protocol = LinkProtocol.Direct
                  });
               }
            }
            if (string.IsNullOrEmpty(currentEpisode.Size)) {
               HtmlNode? sizeTd = row.SelectSingleNode(".//td[3]");
               if (sizeTd != null) {
                  string sz = WebUtility.HtmlDecode(sizeTd.InnerText.Trim()).Replace('\u00A0', ' ').Trim();
                  if (!string.IsNullOrEmpty(sz)) {
                     currentEpisode.Size = sz;
                  }
               }
            }
         }
      }

      if (parsedEpisodes.Count > 0) {
         foreach (var ep in parsedEpisodes) {
            ep.Links.Reverse();
         }

         var episodesBySeason = parsedEpisodes.GroupBy(e => e.SeasonNumber);
         foreach (var sGroup in episodesBySeason) {
            var existingSeason = seriesMedia.Seasons.FirstOrDefault(s => s.Number == sGroup.Key);
            if (existingSeason == null) {
               existingSeason = new SeasonInfo { Number = sGroup.Key, SourceId = seriesMedia.SourceId };
               seriesMedia.Seasons.Add(existingSeason);
            }
            existingSeason.Episodes = sGroup.OrderBy(e => e.EpisodeNumber).ToList();
            if (string.IsNullOrEmpty(existingSeason.SourceId)) {
               existingSeason.SourceId = seriesMedia.SourceId;
            }
            if (string.IsNullOrEmpty(existingSeason.Image)) {
               existingSeason.Image = seriesMedia.Image;
            }
            if (!existingSeason.Year.HasValue && seriesMedia.Year.HasValue) {
               existingSeason.Year = seriesMedia.Year;
            }
            if (string.IsNullOrEmpty(existingSeason.Description) && !string.IsNullOrEmpty(seriesMedia.Description)) {
               existingSeason.Description = seriesMedia.Description;
            }
         }

         if (string.IsNullOrEmpty(seriesMedia.Size)) {
            seriesMedia.Size = parsedEpisodes.FirstOrDefault(e => !string.IsNullOrEmpty(e.Size))?.Size;
         }
      }
   }

   private void ParseVariantsAndSeasons(HtmlDocument doc, MediaBase media) {
      int currentSeasonNum = GetCurrentSeasonNumber(media, doc);

      // Ensure current media is present in its own Variants
      if (!media.Variants.Any(v => v.SourceId == media.SourceId)) {
         media.Variants.Insert(0, media);
      }

      // 1. Liste des autres saisons disponibles
      HtmlNode? seasonUl = doc.DocumentNode.SelectSingleNode("//div[contains(@class,'wa-sub-block')][.//div[contains(@class,'wa-sub-block-title') and contains(.,'saisons')]]//ul[contains(@class,'wa-post-list-ofLinks')]");
      if (seasonUl == null) {
         var allUls = doc.DocumentNode.SelectNodes("//ul[contains(@class,'wa-post-list-ofLinks') and contains(@class,'readable-post-list')]");
         if (allUls != null && allUls.Count > 1) {
            seasonUl = allUls.First();
         }
      }

      if (media is SeriesMedia seriesMedia && seasonUl != null) {
         var seasonLinks = seasonUl.SelectNodes(".//a");
         if (seasonLinks != null) {
            foreach (var sLink in seasonLinks) {
               string href = sLink.GetAttributeValue("href", "");
               if (string.IsNullOrWhiteSpace(href)) continue;
               string seasonSourceId = href.TrimStart('/');

               string sText = WebUtility.HtmlDecode(sLink.InnerText).Trim();
               if (TryExtractSeasonNumber(sText, out int sNum)) {
                  var existing = seriesMedia.Seasons.FirstOrDefault(s => s.Number == sNum);
                  if (existing == null) {
                     seriesMedia.Seasons.Add(new SeasonInfo { Number = sNum, SourceId = seasonSourceId });
                  } else if (string.IsNullOrEmpty(existing.SourceId)) {
                     existing.SourceId = seasonSourceId;
                  }
               }
            }
            seriesMedia.Seasons = seriesMedia.Seasons.OrderBy(s => s.Number).ToList();
         }
      }

      // 2. Liste des autres langues/qualités disponibles
      HtmlNode? qualityUl = doc.DocumentNode.SelectSingleNode("//div[contains(@class,'wa-sub-block')][.//div[contains(@class,'wa-sub-block-title') and (contains(.,'qualit') or contains(.,'langue'))]]//ul[contains(@class,'wa-post-list-ofLinks')]");
      if (qualityUl == null) {
         var allUls = doc.DocumentNode.SelectNodes("//ul[contains(@class,'wa-post-list-ofLinks') and contains(@class,'readable-post-list')]");
         if (allUls != null && allUls.Count > 0) {
            qualityUl = allUls.Last();
         }
      }

      if (qualityUl != null) {
         var qualityLinks = qualityUl.SelectNodes(".//a");
         if (qualityLinks != null) {
            foreach (var qLink in qualityLinks) {
               string href = qLink.GetAttributeValue("href", "");
               if (string.IsNullOrWhiteSpace(href)) continue;
               string variantSourceId = href.TrimStart('/');
               if (media.Variants.Any(v => v.SourceId == variantSourceId)) continue;

               string rawVariantText = WebUtility.HtmlDecode(qLink.InnerText).Trim();
               if (media is SeriesMedia && WawacityRegex.Season().IsMatch(rawVariantText)) {
                  continue;
               }

               string parseTitle = $"{media.Title} {rawVariantText}";
               VideoMediaInfo vInfo = _mediaInfoParserService.ParseMediaTitle(parseTitle, media.Type);

               VideoQualityLevel variantQuality = vInfo.Quality;

               if (media is VideoMedia && media.Variants.OfType<VideoMedia>().Any(existing =>
                   existing.Quality == variantQuality &&
                   (existing.ReleaseType == vInfo.ReleaseType || existing.ReleaseType == VideoReleaseType.Unknown || vInfo.ReleaseType == VideoReleaseType.Unknown) &&
                   existing.IsMulti == vInfo.IsMulti &&
                   (existing.Subtitles.Contains(SubtitleLanguage.French) == vInfo.Subtitles.Contains(SubtitleLanguage.French)) &&
                   ((existing.IsMulti && vInfo.IsMulti) || (existing.AudioLanguages.Count == 0 && vInfo.AudioLanguages.Count == 0) || existing.AudioLanguages.Any(l => vInfo.AudioLanguages.Contains(l))))) {
                  continue;
               }

               MediaBase variantMedia = media switch {
                  AnimeMedia => new AnimeMedia { Title = media.Title },
                  SeriesMedia => new SeriesMedia { Title = media.Title },
                  _ => new MovieMedia { Title = media.Title }
               };

               variantMedia.Title = media.Title;
               variantMedia.Year = media.Year;
               variantMedia.Image = media.Image;
               variantMedia.SourceName = media.SourceName;
               variantMedia.SourceId = variantSourceId;
               if (variantMedia is VideoMedia vVideo) {
                  vVideo.Quality = variantQuality;
                  vVideo.ReleaseType = vInfo.ReleaseType;
                  vVideo.Codec = vInfo.Codec;
                  vVideo.AudioLanguages = [.. vInfo.AudioLanguages];
                  vVideo.Subtitles = [.. vInfo.Subtitles];
               }
               if (variantMedia is SeriesMedia vSeries && media is SeriesMedia parentSeries) {
                  vSeries.Seasons = parentSeries.Seasons.Select(s => new SeasonInfo {
                     Number = s.Number,
                     SourceId = s.Number == currentSeasonNum ? variantSourceId : null,
                     Year = s.Year,
                     Image = s.Image,
                     Description = s.Description
                  }).ToList();
               }

               media.Variants.Add(variantMedia);
            }
         }
      }
   }

   private static bool IsPartLink(string label) {
      if (string.IsNullOrWhiteSpace(label)) return false;
      return WawacityRegex.PartLink().IsMatch(label);
   }

   private static List<MediaLink> ParseLinks(HtmlNodeCollection? linkRows) {
      if (linkRows is null) return [];
      List<MediaLink> results = [];
      foreach (HtmlNode row in linkRows) {
         HtmlNode? linkNode = row.SelectSingleNode(".//a");
         string href = linkNode?.GetAttributeValue("href", "") ?? "";
         if (string.IsNullOrWhiteSpace(href)) continue;

         HtmlNode? bNode = linkNode?.SelectSingleNode(".//b");
         string label = WebUtility.HtmlDecode(bNode?.InnerText ?? linkNode?.InnerText ?? "").Trim();
         if (IsPartLink(label)) {
            continue;
         }

         results.Add(new MediaLink {
            Url = href,
            Protocol = LinkProtocol.Direct,
         });
      }
      results.Reverse();
      return results;
   }
}
