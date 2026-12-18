using HtmlAgilityPack;
using MediaSphereCore.Enums;
using MediaSphereCore.Media;

namespace WawacitySourcePlugin.Handlers;

internal interface IWawacityMediaHandler {
   bool CanHandle(MediaType type);
   string BuildLatestsUrl(string baseUrl, MediaType type, string? subCategory);
   string BuildSearchUrl(string baseUrl, string query, MediaType type, int page);
   MediaBase? ParseListBlock(HtmlNode block, MediaType type, string baseUrl, string sourceName);
   void EnrichDetails(HtmlDocument doc, MediaBase media, string baseUrl);
}
