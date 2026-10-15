using System.Globalization;
using System.Text;
using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;
using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Models;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public class MediaAggregationService(ISettingsService settingsService) : IMediaAggregationService {
   private readonly ISettingsService _settingsService = settingsService;

   public IEnumerable<MediaBase> Aggregate(IEnumerable<MediaBase> mediaItems) {
      if (!mediaItems.Any()) return [];

      var prefs = _settingsService.Settings.Preferences;
      List<MediaBase> aggregatedResults = [];

      // Partitionner par SourceName et MediaType
      var sourceGroups = mediaItems.GroupBy(m => (m.SourceName, m.Type));

      foreach (var sourceGroup in sourceGroups) {
         var (_, mediaType) = sourceGroup.Key;

         if (mediaType == MediaType.Movie) {
            // Regroupement des films par titre normalisé
            var titleGroups = sourceGroup.GroupBy(m => NormalizeTitle(m.Title));

            foreach (var titleGroup in titleGroups) {
               // Pour éviter de fusionner des remakes (ex: Dune 1984 vs Dune 2021),
               // on vérifie si plusieurs années distinctes supérieures à 1900 existent.
               var yearsPresent = titleGroup
                  .Where(m => m.Year.HasValue && m.Year.Value > 1900)
                  .Select(m => m.Year!.Value)
                  .Distinct()
                  .ToList();

               if (yearsPresent.Count > 1) {
                  // Sous-groupes par année pour les films avec années divergentes
                  var subGroups = titleGroup.GroupBy(m => (m.Year.HasValue && m.Year.Value > 1900) ? m.Year.Value : 0);
                  foreach (var subGroup in subGroups) {
                     aggregatedResults.Add(BuildCanonicalMovie(subGroup, prefs));
                  }
               } else {
                  aggregatedResults.Add(BuildCanonicalMovie(titleGroup, prefs));
               }
            }
         } else {
            // Autres types (séries, animes, musique...) : on initialise Variants avec l'élément lui-même
            foreach (var item in sourceGroup) {
               if (item.Variants.Count == 0) {
                  item.Variants = [item];
               }
               aggregatedResults.Add(item);
            }
         }
      }

      return aggregatedResults;
   }

   public IEnumerable<MediaBase> SortByRelevance(IEnumerable<MediaBase> mediaItems, string query) {
      if (string.IsNullOrWhiteSpace(query)) return mediaItems;

      string normQuery = NormalizeTitle(query);

      return mediaItems.OrderByDescending(m => {
         string normTitle = NormalizeTitle(m.Title);

         // 1. Correspondance exacte sur le titre
         if (normTitle == normQuery) return 1000.0;

         // 2. Bonus si le titre commence par la requête ou contient la requête
         double matchBonus = 0;
         if (normTitle.StartsWith(normQuery, StringComparison.OrdinalIgnoreCase)) {
            matchBonus = 250.0;
         } else if (normTitle.Contains(normQuery, StringComparison.OrdinalIgnoreCase)) {
            matchBonus = 120.0;
         }

         // 3. Similarité Levenshtein sur le titre (0.0 à 100.0)
         double levScore = CalculateLevenshteinSimilarity(normQuery, normTitle) * 100.0;

         // 4. Bonus secondaire si la description contient le terme recherché
         double descBonus = 0;
         if (!string.IsNullOrWhiteSpace(m.Description) &&
             m.Description.Contains(query, StringComparison.OrdinalIgnoreCase)) {
            descBonus = 25.0;
         }

         return matchBonus + levScore + descBonus;
      }).ThenByDescending(m => m.Year ?? 0);
   }

   private static MediaBase BuildCanonicalMovie(IEnumerable<MediaBase> group, MediaPreferencesSettings prefs) {
      // Trier toutes les versions selon les préférences de l'utilisateur (du meilleur au moins bon)
      var sortedVariants = group
         .OrderByDescending(v => CalculateVariantScore(v, prefs))
         .ToList();

      // Le premier élément (le mieux noté) devient le média canonique affiché
      MediaBase best = sortedVariants[0];
      best.Variants = sortedVariants;
      return best;
   }

   public static int CalculateVariantScore(MediaBase media, MediaPreferencesSettings prefs) {
      if (media is not VideoMedia video) return 0;

      // --- Score Qualité ---
      int resScore = 0;
      int resIndex = prefs.PreferredResolutions.IndexOf(video.Quality);
      if (resIndex >= 0) {
         resScore = (prefs.PreferredResolutions.Count - resIndex) * 10;
      }

      int relScore = 0;
      if (video.ReleaseType != VideoReleaseType.Unknown) {
         int relIndex = prefs.PreferredReleaseTypes.IndexOf(video.ReleaseType);
         if (relIndex >= 0) {
            relScore = (prefs.PreferredReleaseTypes.Count - relIndex);
         }
      }
      int qualityScore = resScore + relScore;

      // --- Score Langue ---
      int bestLangRank = int.MaxValue;
      if (video.AudioLanguages.Count > 0) {
         foreach (var lang in video.AudioLanguages) {
            int idx = prefs.PreferredLanguages.IndexOf(lang);
            if (idx >= 0 && idx < bestLangRank) {
               bestLangRank = idx;
            }
         }
      }

      int langScore = 0;
      if (bestLangRank != int.MaxValue) {
         langScore = (prefs.PreferredLanguages.Count - bestLangRank) * 100;
      }

      // Si PreferMulti est actif, on ajoute un bonus significatif pour les releases MULTI
      // qui contiennent une langue préférée
      if (prefs.PreferMulti && video.IsMulti && bestLangRank != int.MaxValue) {
         langScore += 50;
      }

      // --- Arbitrage Qualité vs Langue ---
      if (prefs.PriorityOrder == PreferencePriority.LanguageFirst) {
         return (langScore * 1000) + qualityScore;
      } else {
         return (qualityScore * 1000) + langScore;
      }
   }

   public static string NormalizeTitle(string title) {
      if (string.IsNullOrWhiteSpace(title)) return string.Empty;

      // Suppression des accents / signes diacritiques
      string normalized = title.Normalize(NormalizationForm.FormD);
      StringBuilder sb = new StringBuilder();
      foreach (char c in normalized) {
         UnicodeCategory uc = CharUnicodeInfo.GetUnicodeCategory(c);
         if (uc != UnicodeCategory.NonSpacingMark) {
            sb.Append(c);
         }
      }
      string clean = sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();

      // Remplacement de la ponctuation par des espaces
      StringBuilder alphaNumOnly = new StringBuilder();
      foreach (char c in clean) {
         if (char.IsLetterOrDigit(c)) {
            alphaNumOnly.Append(c);
         } else {
            alphaNumOnly.Append(' ');
         }
      }

      return string.Join(" ", alphaNumOnly.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
   }

   private static double CalculateLevenshteinSimilarity(string s1, string s2) {
      if (string.IsNullOrEmpty(s1)) return string.IsNullOrEmpty(s2) ? 1.0 : 0.0;
      if (string.IsNullOrEmpty(s2)) return 0.0;

      int dist = LevenshteinDistance(s1, s2);
      int maxLen = Math.Max(s1.Length, s2.Length);
      return 1.0 - ((double)dist / maxLen);
   }

   private static int LevenshteinDistance(string s1, string s2) {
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
