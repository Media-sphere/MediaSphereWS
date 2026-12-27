using HtmlAgilityPack;
using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;
using System.Net;

namespace WawacitySourcePlugin.Handlers;

internal abstract class WawacityVideoHandlerBase(IVideoMediaInfoParserService mediaInfoParserService) : IWawacityMediaHandler {
   protected readonly IVideoMediaInfoParserService MediaInfoParserService = mediaInfoParserService;

   public abstract bool CanHandle(MediaType type);
   public abstract string BuildLatestsUrl(string baseUrl, MediaType type, string? subCategory);
   public abstract string BuildSearchUrl(string baseUrl, string query, MediaType type, int page);
   public abstract MediaBase? ParseListBlock(HtmlNode block, MediaType type, string baseUrl, string sourceName);
   public abstract void EnrichDetails(HtmlDocument doc, MediaBase media, string baseUrl);

   protected static int? ResolveYear(string? rawYear, int? parsedTitleYear) {
      if (int.TryParse(rawYear, out int y) && y >= 1900 && y <= 2100) return y;
      if (parsedTitleYear.HasValue && parsedTitleYear.Value >= 1900 && parsedTitleYear.Value <= 2100) return parsedTitleYear.Value;
      return null;
   }

   protected static VideoQualityLevel ResolveWawacityQuality(MediaType type, VideoQualityLevel parsedQuality) => type switch {
      // Wawacity anime releases without an explicit resolution default to 1080p.
      MediaType.Anime when parsedQuality == VideoQualityLevel.Unknown => VideoQualityLevel.FHD,

      // On Wawacity series, the quality labels are fixed: VF/VOSTFR = 720p, VF HD/VOSTFR HD = 1080p (UHD/4K stays UHD).
      MediaType.Series when parsedQuality == VideoQualityLevel.HD => VideoQualityLevel.FHD,
      MediaType.Series when parsedQuality == VideoQualityLevel.Unknown => VideoQualityLevel.HD,

      _ => parsedQuality
   };

   protected void EnrichVideoTitleMetadata(HtmlDocument doc, VideoMedia vMedia) {
      HtmlNode? pageTitleNode = doc.DocumentNode.SelectSingleNode("//h1[contains(@class,'wa-block-title')]");
      if (pageTitleNode == null) return;

      string rawH1 = WebUtility.HtmlDecode(pageTitleNode.InnerText).Trim();
      int sepIndex = rawH1.IndexOf('»');
      if (sepIndex >= 0 && sepIndex < rawH1.Length - 1) {
         rawH1 = rawH1[(sepIndex + 1)..].Trim();
      }

      VideoMediaInfo pageInfo = MediaInfoParserService.ParseMediaTitle(rawH1, vMedia.Type);
      VideoQualityLevel resolvedQuality = ResolveWawacityQuality(vMedia.Type, pageInfo.Quality);
      if (resolvedQuality != VideoQualityLevel.Unknown) {
         vMedia.Quality = resolvedQuality;
      }
      if (pageInfo.ReleaseType != VideoReleaseType.Unknown) vMedia.ReleaseType = pageInfo.ReleaseType;
      if (pageInfo.Codec != VideoCodec.Unknown) vMedia.Codec = pageInfo.Codec;
      if (pageInfo.AudioLanguages.Count > 0) vMedia.AudioLanguages = [.. pageInfo.AudioLanguages];
      if (pageInfo.Subtitles.Count > 0) vMedia.Subtitles = [.. pageInfo.Subtitles];
   }

   protected void ParseQualityVariants(HtmlDocument doc, VideoMedia media, int? currentSeasonNum = null) {
      if (!media.Variants.Any(v => v.SourceId == media.SourceId)) {
         media.Variants.Insert(0, media);
      }

      HtmlNode? qualityUl = doc.DocumentNode.SelectSingleNode("//div[contains(@class,'wa-sub-block')][.//div[contains(@class,'wa-sub-block-title') and (contains(.,'qualit') or contains(.,'langue'))]]//ul[contains(@class,'wa-post-list-ofLinks')]");
      if (qualityUl == null) {
         var allUls = doc.DocumentNode.SelectNodes("//ul[contains(@class,'wa-post-list-ofLinks') and contains(@class,'readable-post-list')]");
         if (allUls != null && allUls.Count > 0) {
            qualityUl = allUls.Last();
         }
      }

      var qualityLinks = qualityUl?.SelectNodes(".//a");
      if (qualityLinks == null) return;

      foreach (var qLink in qualityLinks) {
         string href = qLink.GetAttributeValue("href", "");
         if (string.IsNullOrWhiteSpace(href)) continue;

         string variantSourceId = href.TrimStart('/');
         if (media.Variants.Any(v => v.SourceId == variantSourceId)) continue;

         string rawVariantText = WebUtility.HtmlDecode(qLink.InnerText).Trim();
         if (media is SeriesMedia && WawacityRegex.Season().IsMatch(rawVariantText)) {
            continue;
         }

         VideoMediaInfo vInfo = MediaInfoParserService.ParseMediaTitle($"{media.Title} {rawVariantText}", media.Type);
         vInfo.Quality = ResolveWawacityQuality(media.Type, vInfo.Quality);

         if (media.Variants.OfType<VideoMedia>().Any(existing =>
             existing.Quality == vInfo.Quality &&
             (existing.ReleaseType == vInfo.ReleaseType || existing.ReleaseType == VideoReleaseType.Unknown || vInfo.ReleaseType == VideoReleaseType.Unknown) &&
             existing.IsMulti == vInfo.IsMulti &&
             (existing.Subtitles.Contains(SubtitleLanguage.French) == vInfo.Subtitles.Contains(SubtitleLanguage.French)) &&
             ((existing.IsMulti && vInfo.IsMulti) || (existing.AudioLanguages.Count == 0 && vInfo.AudioLanguages.Count == 0) || existing.AudioLanguages.Any(l => vInfo.AudioLanguages.Contains(l))))) {
            continue;
         }

         VideoMedia variantMedia = media switch {
            AnimeMedia => new AnimeMedia { Title = media.Title },
            SeriesMedia => new SeriesMedia { Title = media.Title },
            _ => new MovieMedia { Title = media.Title }
         };

         variantMedia.Year = media.Year;
         variantMedia.Image = media.Image;
         variantMedia.SourceName = media.SourceName;
         variantMedia.SourceId = variantSourceId;
         variantMedia.Quality = vInfo.Quality;
         variantMedia.ReleaseType = vInfo.ReleaseType;
         variantMedia.Codec = vInfo.Codec;
         variantMedia.AudioLanguages = [.. vInfo.AudioLanguages];
         variantMedia.Subtitles = [.. vInfo.Subtitles];

         if (variantMedia is SeriesMedia vSeries && media is SeriesMedia parentSeries && currentSeasonNum.HasValue) {
            vSeries.Seasons = parentSeries.Seasons.Select(s => new SeasonInfo {
               Number = s.Number,
               SourceId = s.Number == currentSeasonNum.Value ? variantSourceId : null,
               Year = s.Year,
               Image = s.Image,
               Description = s.Description
            }).ToList();
         }

         media.Variants.Add(variantMedia);
      }
   }
}
