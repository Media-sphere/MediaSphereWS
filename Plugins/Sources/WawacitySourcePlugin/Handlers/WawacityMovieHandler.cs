using HtmlAgilityPack;
using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;

namespace WawacitySourcePlugin.Handlers;

internal sealed class WawacityMovieHandler(IVideoMediaInfoParserService mediaInfoParserService)
   : WawacityVideoHandlerBase(mediaInfoParserService) {

   public override bool CanHandle(MediaType type) => type is MediaType.Movie or MediaType.Video;

   public override string BuildLatestsUrl(string baseUrl, MediaType type, string? subCategory) =>
      $"{baseUrl}?p={GetCategoryParam(type)}&no-bluray";

   public override string BuildSearchUrl(string baseUrl, string query, MediaType type, int page) =>
      $"{baseUrl}?search={Uri.EscapeDataString(query)}&p={GetCategoryParam(type)}&page={page}";

   public override MediaBase? ParseListBlock(HtmlNode block, MediaType type, string baseUrl, string sourceName) {
      if (!WawacityHtmlHelper.TryExtractBlockHeader(block, baseUrl, out string rawTitle, out string sourceId, out string imageUrl)) {
         return null;
      }

      string rawYear = block.SelectSingleNode(".//li[4]/b")?.InnerText.Trim() ?? "0";
      VideoMediaInfo mediaInfo = MediaInfoParserService.ParseMediaTitle(rawTitle, type);

      return new MovieMedia {
         Title = mediaInfo.Title,
         Year = ResolveYear(rawYear, mediaInfo.Year),
         SourceId = sourceId,
         Image = imageUrl,
         SourceName = sourceName,
         Quality = mediaInfo.Quality,
         ReleaseType = mediaInfo.ReleaseType,
         AudioLanguages = [.. mediaInfo.AudioLanguages],
         Subtitles = [.. mediaInfo.Subtitles]
      };
   }

   public override void EnrichDetails(HtmlDocument doc, MediaBase media, string baseUrl) {
      if (media is VideoMedia vMedia) {
         EnrichVideoTitleMetadata(doc, vMedia);
      }

      WawacityHtmlHelper.ExtractCommonDetails(doc, media, baseUrl);
      WawacityHtmlHelper.ParseStandardDdlLinks(doc, media);

      if (media is VideoMedia video) {
         ParseQualityVariants(doc, video);
      }
   }

   private static string GetCategoryParam(MediaType type) =>
      type == MediaType.Video ? "autres-videos" : "films";
}
