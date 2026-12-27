using HtmlAgilityPack;
using MediaSphereCore.Enums;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;
using System.Net;

namespace WawacitySourcePlugin.Handlers;

internal sealed class WawacitySeriesHandler(IVideoMediaInfoParserService mediaInfoParserService)
   : WawacityVideoHandlerBase(mediaInfoParserService) {

   public override bool CanHandle(MediaType type) => type is MediaType.Series or MediaType.Anime;

   public override string BuildLatestsUrl(string baseUrl, MediaType type, string? subCategory) =>
      type == MediaType.Series
         ? $"{baseUrl}?p=series&s=vf-hq"
         : $"{baseUrl}?p=mangas&no-bluray";

   public override string BuildSearchUrl(string baseUrl, string query, MediaType type, int page) {
      string cat = type == MediaType.Anime ? "mangas" : "series";
      return $"{baseUrl}?search={Uri.EscapeDataString(query)}&p={cat}&page={page}";
   }

   public override MediaBase? ParseListBlock(HtmlNode block, MediaType type, string baseUrl, string sourceName) {
      if (!WawacityHtmlHelper.TryExtractBlockHeader(block, baseUrl, out string rawTitle, out string sourceId, out string imageUrl)) {
         return null;
      }

      HtmlNode? yearNode = block.SelectSingleNode(".//li[5]/b") ?? block.SelectSingleNode(".//li[4]/b");
      string rawYear = yearNode?.InnerText.Trim() ?? "0";
      VideoMediaInfo mediaInfo = MediaInfoParserService.ParseMediaTitle(rawTitle, type);
      int? parsedYear = ResolveYear(rawYear, mediaInfo.Year);

      SeriesMedia series = type == MediaType.Anime
         ? new AnimeMedia { Title = mediaInfo.Title }
         : new SeriesMedia { Title = mediaInfo.Title };

      series.Year = parsedYear;
      series.SourceId = sourceId;
      series.Image = imageUrl;
      series.SourceName = sourceName;
      series.Quality = ResolveWawacityQuality(type, mediaInfo.Quality);
      series.ReleaseType = mediaInfo.ReleaseType;
      series.Codec = mediaInfo.Codec;
      series.AudioLanguages = [.. mediaInfo.AudioLanguages];
      series.Subtitles = [.. mediaInfo.Subtitles];

      if (mediaInfo.Season.HasValue) {
         series.Seasons.Add(new SeasonInfo {
            Number = mediaInfo.Season.Value,
            SourceId = sourceId,
            Year = parsedYear,
            Image = imageUrl
         });
      }

      return series;
   }

   public override void EnrichDetails(HtmlDocument doc, MediaBase media, string baseUrl) {
      if (media is not SeriesMedia seriesMedia) return;

      EnrichVideoTitleMetadata(doc, seriesMedia);
      WawacityHtmlHelper.ExtractCommonDetails(doc, seriesMedia, baseUrl);

      int currentSeasonNum = GetCurrentSeasonNumber(seriesMedia, doc);

      HtmlNode? ddlTable = doc.DocumentNode.SelectSingleNode("//table[@id='DDLLinks']");
      if (ddlTable != null) {
         ParseSeriesEpisodes(ddlTable, seriesMedia, currentSeasonNum);
      }

      ParseOtherSeasons(doc, seriesMedia);
      ParseQualityVariants(doc, seriesMedia, currentSeasonNum);
   }

   private static int GetCurrentSeasonNumber(SeriesMedia series, HtmlDocument doc) {
      HtmlNode? pageTitleNode = doc.DocumentNode.SelectSingleNode("//h1[contains(@class,'wa-block-title')]");
      if (pageTitleNode != null && WawacityHtmlHelper.TryExtractSeasonNumber(pageTitleNode.InnerText, out int titleSeason)) {
         return titleSeason;
      }
      if (WawacityHtmlHelper.TryExtractSeasonNumber(series.SourceId, out int urlSeason)) {
         return urlSeason;
      }
      var matching = series.Seasons.FirstOrDefault(sn => sn.SourceId == series.SourceId);
      if (matching != null && matching.Number > 0) return matching.Number;
      if (series.Seasons.Count > 0 && series.Seasons[0].Number > 0) return series.Seasons[0].Number;
      return 1;
   }

   private static void ParseSeriesEpisodes(HtmlNode ddlTable, SeriesMedia seriesMedia, int currentSeasonNum) {
      var rows = ddlTable.SelectNodes(".//tr");
      if (rows == null) return;

      List<EpisodeMedia> parsedEpisodes = [];
      EpisodeMedia? currentEpisode = null;

      foreach (HtmlNode row in rows) {
         string rowClass = row.GetAttributeValue("class", "");
         if (rowClass.Contains("episode-title")) {
            string rowText = WebUtility.HtmlDecode(row.InnerText);
            if (WawacityHtmlHelper.TryExtractEpisodeNumber(rowText, out int epNum)) {
               int sNum = WawacityHtmlHelper.TryExtractSeasonNumber(rowText, out int matchedS) ? matchedS : currentSeasonNum;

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
                  Codec = seriesMedia.Codec,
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
               if (!string.IsNullOrWhiteSpace(href) && !WawacityHtmlHelper.IsPartLink(label)) {
                  currentEpisode.Links.Add(MediaLink.CreateDirect(href, DirectLinkType.Hoster));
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

      if (parsedEpisodes.Count == 0) return;

      foreach (var ep in parsedEpisodes) {
         ep.Links.Reverse();
      }

      foreach (var sGroup in parsedEpisodes.GroupBy(e => e.SeasonNumber)) {
         var existingSeason = seriesMedia.Seasons.FirstOrDefault(s => s.Number == sGroup.Key);
         if (existingSeason == null) {
            existingSeason = new SeasonInfo { Number = sGroup.Key, SourceId = seriesMedia.SourceId };
            seriesMedia.Seasons.Add(existingSeason);
         }
         existingSeason.Episodes = sGroup.OrderBy(e => e.EpisodeNumber).ToList();
         if (string.IsNullOrEmpty(existingSeason.SourceId)) existingSeason.SourceId = seriesMedia.SourceId;
         if (string.IsNullOrEmpty(existingSeason.Image)) existingSeason.Image = seriesMedia.Image;
         if (!existingSeason.Year.HasValue && seriesMedia.Year.HasValue) existingSeason.Year = seriesMedia.Year;
         if (string.IsNullOrEmpty(existingSeason.Description) && !string.IsNullOrEmpty(seriesMedia.Description)) {
            existingSeason.Description = seriesMedia.Description;
         }
      }

      if (string.IsNullOrEmpty(seriesMedia.Size)) {
         seriesMedia.Size = parsedEpisodes.FirstOrDefault(e => !string.IsNullOrEmpty(e.Size))?.Size;
      }
   }

   private static void ParseOtherSeasons(HtmlDocument doc, SeriesMedia seriesMedia) {
      HtmlNode? seasonUl = doc.DocumentNode.SelectSingleNode("//div[contains(@class,'wa-sub-block')][.//div[contains(@class,'wa-sub-block-title') and contains(.,'saisons')]]//ul[contains(@class,'wa-post-list-ofLinks')]");
      if (seasonUl == null) {
         var allUls = doc.DocumentNode.SelectNodes("//ul[contains(@class,'wa-post-list-ofLinks') and contains(@class,'readable-post-list')]");
         if (allUls != null && allUls.Count > 1) {
            seasonUl = allUls.First();
         }
      }

      var seasonLinks = seasonUl?.SelectNodes(".//a");
      if (seasonLinks == null) return;

      foreach (var sLink in seasonLinks) {
         string href = sLink.GetAttributeValue("href", "");
         if (string.IsNullOrWhiteSpace(href)) continue;

         string seasonSourceId = href.TrimStart('/');
         string sText = WebUtility.HtmlDecode(sLink.InnerText).Trim();
         if (WawacityHtmlHelper.TryExtractSeasonNumber(sText, out int sNum)) {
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
