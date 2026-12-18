using HtmlAgilityPack;
using MediaSphereCore.Helpers;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LibGenSourcePlugin;

internal static partial class LibGenParsingHelper {
   public static string? ResolveUrl(string baseUrl, string? href) {
      if (string.IsNullOrWhiteSpace(href)) return null;
      href = href.Trim();
      if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
          href.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) {
         return href;
      }
      return baseUrl + href.TrimStart('/');
   }

   public static string? UpgradeCoverUrl(string? url) {
      if (string.IsNullOrWhiteSpace(url)) return null;
      return SmallCoverSuffixRegex().Replace(url, "$1");
   }

   public static string? CleanText(string? raw) {
      if (string.IsNullOrWhiteSpace(raw)) return null;
      string decoded = WebUtility.HtmlDecode(raw);
      string collapsed = WhitespaceRegex().Replace(decoded, " ").Trim();
      return string.IsNullOrEmpty(collapsed) ? null : collapsed;
   }

   public static string? StripHtml(string raw) {
      HtmlDocument doc = HtmlHelper.LoadDocument(raw);
      return CleanText(doc.DocumentNode.InnerText);
   }

   public static string? ExtractQueryParam(string url, string paramName) {
      if (string.IsNullOrWhiteSpace(url)) return null;
      string decoded = WebUtility.HtmlDecode(url);
      int qIdx = decoded.IndexOf('?');
      if (qIdx < 0) return null;

      string query = decoded[(qIdx + 1)..];
      foreach (string part in query.Split('&', StringSplitOptions.RemoveEmptyEntries)) {
         int eqIdx = part.IndexOf('=');
         if (eqIdx <= 0) continue;
         string key = part[..eqIdx];
         if (key.Equals(paramName, StringComparison.OrdinalIgnoreCase)) {
            string val = Uri.UnescapeDataString(part[(eqIdx + 1)..]).Trim();
            return string.IsNullOrEmpty(val) ? null : val;
         }
      }
      return null;
   }

   public static string? ExtractMd5(string? text) {
      if (string.IsNullOrWhiteSpace(text)) return null;
      Match match = Md5Regex().Match(text);
      return match.Success ? match.Value : null;
   }

   public static int? ParseYear(string? text) {
      if (string.IsNullOrWhiteSpace(text)) return null;
      Match match = YearRegex().Match(text);
      if (match.Success && int.TryParse(match.Value, out int year) && year >= 1000 && year <= 2100) {
         return year;
      }
      return null;
   }

   public static int? ParsePositiveInt(string? text) {
      if (string.IsNullOrWhiteSpace(text)) return null;
      Match match = DigitsRegex().Match(text);
      if (match.Success && int.TryParse(match.Value, out int value) && value > 0) {
         return value;
      }
      return null;
   }

   public static string? PickBestIsbn(string? raw) {
      if (string.IsNullOrWhiteSpace(raw)) return null;
      var parts = raw.Split([';', ',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                     .Select(p => p.Replace("-", ""))
                     .Where(p => p.Length is 10 or 13)
                     .ToList();
      if (parts.Count == 0) return null;
      return parts.FirstOrDefault(p => p.Length == 13) ?? parts[0];
   }

   public static string? GetJsonString(JsonElement obj, string propertyName) {
      if (!obj.TryGetProperty(propertyName, out JsonElement prop)) return null;
      string? val = prop.ValueKind == JsonValueKind.String ? prop.GetString() : prop.ToString();
      return string.IsNullOrWhiteSpace(val) ? null : val.Trim();
   }

   public static string MapIsoLanguage(string code) => code.ToLowerInvariant() switch {
      "fre" or "fra" or "fr" => "French",
      "eng" or "en" => "English",
      "deu" or "ger" or "de" => "German",
      "spa" or "es" => "Spanish",
      "ita" or "it" => "Italian",
      "rus" or "ru" => "Russian",
      "por" or "pt" => "Portuguese",
      "jpn" or "ja" => "Japanese",
      "zho" or "chi" or "zh" => "Chinese",
      _ => code
   };

   [GeneratedRegex(@"\s+")]
   private static partial Regex WhitespaceRegex();

   [GeneratedRegex(@"\b(1[0-9]{3}|20[0-9]{2}|2100)\b")]
   private static partial Regex YearRegex();

   [GeneratedRegex(@"\d+")]
   private static partial Regex DigitsRegex();

   [GeneratedRegex(@"[a-fA-F0-9]{32}")]
   private static partial Regex Md5Regex();

   [GeneratedRegex(@"_small(\.[a-zA-Z0-9]+)$", RegexOptions.IgnoreCase)]
   private static partial Regex SmallCoverSuffixRegex();
}
