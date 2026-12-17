using System.Globalization;
using System.Text;

namespace MediaSphereWS.Helpers;

/// <summary>
/// Utility methods for title normalization and Levenshtein string similarity.
/// </summary>
public static class StringSimilarityHelper {
   public static string NormalizeTitle(string title) {
      if (string.IsNullOrWhiteSpace(title)) return string.Empty;

      // Suppression des accents / signes diacritiques
      string normalized = title.Normalize(NormalizationForm.FormD);
      StringBuilder sb = new();
      foreach (char c in normalized) {
         UnicodeCategory uc = CharUnicodeInfo.GetUnicodeCategory(c);
         if (uc != UnicodeCategory.NonSpacingMark) {
            sb.Append(c);
         }
      }
      string clean = sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();

      // Remplacement de la ponctuation par des espaces
      StringBuilder alphaNumOnly = new();
      foreach (char c in clean) {
         if (char.IsLetterOrDigit(c)) {
            alphaNumOnly.Append(c);
         } else {
            alphaNumOnly.Append(' ');
         }
      }

      return string.Join(" ", alphaNumOnly.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
   }

   public static double CalculateLevenshteinSimilarity(string s1, string s2) {
      if (string.IsNullOrEmpty(s1)) return string.IsNullOrEmpty(s2) ? 1.0 : 0.0;
      if (string.IsNullOrEmpty(s2)) return 0.0;

      int dist = LevenshteinDistance(s1, s2);
      int maxLen = Math.Max(s1.Length, s2.Length);
      return 1.0 - ((double)dist / maxLen);
   }

   public static int LevenshteinDistance(string s1, string s2) {
      int[,] d = new int[s1.Length + 1, s2.Length + 1];

      for (int i = 0; i <= s1.Length; i++) d[i, 0] = i;
      for (int j = 0; j <= s2.Length; j++) d[0, j] = j;

      for (int i = 1; i <= s1.Length; i++) {
         for (int j = 1; j <= s2.Length; j++) {
            int cost = (s1[i - 1] == s2[j - 1]) ? 0 : 1;
            d[i, j] = Math.Min(
               Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
               d[i - 1, j - 1] + cost
            );
         }
      }

      return d[s1.Length, s2.Length];
   }
}
