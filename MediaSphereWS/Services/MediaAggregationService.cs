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

      // Partitionner par SourceName et MediaType effectif
      var sourceGroups = mediaItems.GroupBy(m => (m.SourceName, GetEffectiveMediaType(m)));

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
                  var subGroups = titleGroup.GroupBy(m => (m.Year.HasValue && m.Year.Value > 1900) ? m.Year.Value : 0);
                  foreach (var subGroup in subGroups) {
                     aggregatedResults.Add(BuildCanonicalMovie(subGroup, prefs));
                  }
               } else {
                  aggregatedResults.Add(BuildCanonicalMovie(titleGroup, prefs));
               }
            }
         } else if (mediaType == MediaType.Series || mediaType == MediaType.Anime) {
            // Regroupement des séries et animes par titre normalisé (toutes saisons confondues)
            var titleGroups = sourceGroup.GroupBy(m => NormalizeTitle(m.Title));

            foreach (var titleGroup in titleGroups) {
               aggregatedResults.Add(BuildCanonicalSeries(titleGroup, mediaType, prefs));
            }
         } else {
            // Autres types (musique, livres, logiciels...)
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

   private static MediaType GetEffectiveMediaType(MediaBase m) =>
      m is EpisodeMedia ep ? ep.ParentType : m.Type;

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

   private static MediaBase BuildCanonicalSeries(IEnumerable<MediaBase> group, MediaType targetMediaType, MediaPreferencesSettings prefs) {
      var items = group.ToList();
      if (items.Count == 0) throw new InvalidOperationException("Cannot build canonical series from empty group");

      var episodes = items.OfType<EpisodeMedia>().ToList();
      var existingSeries = items.OfType<SeriesMedia>().ToList();

      List<SeriesMedia> variants = [];

      if (episodes.Count > 0) {
         // Grouper les épisodes par profil de déclinaison (qualité, release, langues, codec, isMulti)
         var signatureGroups = episodes.GroupBy(e => (
            e.Quality,
            e.ReleaseType,
            e.Codec,
            e.IsMulti,
            AudioLangs: string.Join(",", e.AudioLanguages.OrderBy(x => x)),
            Subs: string.Join(",", e.Subtitles.OrderBy(x => x))
         ));

         // Tous les épisodes distincts (Saison, Numéro) présents dans l'ensemble des releases
         var allExpectedEpisodes = episodes
            .Select(e => (e.SeasonNumber, e.EpisodeNumber))
            .Distinct()
            .OrderBy(x => x.SeasonNumber)
            .ThenBy(x => x.EpisodeNumber)
            .ToList();

         foreach (var sigGroup in signatureGroups) {
            var rep = sigGroup.First();
            SeriesMedia variantSeries = targetMediaType == MediaType.Anime
               ? new AnimeMedia { Title = items[0].Title }
               : new SeriesMedia { Title = items[0].Title };

            variantSeries.Title = items[0].Title;
            variantSeries.SourceName = rep.SourceName;
            variantSeries.SourceId = rep.SourceId;
            variantSeries.Year = items.FirstOrDefault(i => i.Year.HasValue && i.Year.Value > 0)?.Year;
            variantSeries.Image = items.FirstOrDefault(i => !string.IsNullOrEmpty(i.Image))?.Image;
            variantSeries.Quality = rep.Quality;
            variantSeries.ReleaseType = rep.ReleaseType;
            variantSeries.Codec = rep.Codec;
            variantSeries.AudioLanguages = [.. rep.AudioLanguages];
            variantSeries.Subtitles = [.. rep.Subtitles];

            // Construire les saisons et épisodes
            var episodesBySeason = sigGroup.GroupBy(e => e.SeasonNumber);
            foreach (var seasonGroup in episodesBySeason.OrderBy(s => s.Key)) {
               var season = new SeasonInfo { Number = seasonGroup.Key };
               var epDict = seasonGroup
                  .GroupBy(e => e.EpisodeNumber)
                  .ToDictionary(g => g.Key, g => g.First());

               var seasonExpectedEps = allExpectedEpisodes
                  .Where(x => x.SeasonNumber == seasonGroup.Key)
                  .Select(x => x.EpisodeNumber)
                  .ToList();

               foreach (var epNum in seasonExpectedEps) {
                  if (epDict.TryGetValue(epNum, out var ep)) {
                     season.Episodes.Add(new EpisodeMedia {
                        SourceId = ep.SourceId,
                        SourceName = ep.SourceName,
                        Title = variantSeries.Title,
                        EpisodeTitle = ResolveEpisodeTitle(ep, variantSeries.Title),
                        Year = variantSeries.Year,
                        Image = variantSeries.Image,
                        ParentType = targetMediaType,
                        SeasonNumber = seasonGroup.Key,
                        EpisodeNumber = ep.EpisodeNumber,
                        Size = ep.Size,
                        Quality = ep.Quality,
                        ReleaseType = ep.ReleaseType,
                        Codec = ep.Codec,
                        AudioLanguages = [.. ep.AudioLanguages],
                        Subtitles = [.. ep.Subtitles],
                        Links = [.. ep.Links]
                     });
                  } else {
                     // Fallback si manquant dans cette qualité
                     var fallbackEp = episodes
                        .Where(e => e.SeasonNumber == seasonGroup.Key && e.EpisodeNumber == epNum)
                        .OrderByDescending(e => CalculateVariantScore(e, prefs))
                        .FirstOrDefault();

                     if (fallbackEp != null) {
                        season.Episodes.Add(new EpisodeMedia {
                           SourceId = fallbackEp.SourceId,
                           SourceName = fallbackEp.SourceName,
                           Title = variantSeries.Title,
                           EpisodeTitle = ResolveEpisodeTitle(fallbackEp, variantSeries.Title),
                           Year = variantSeries.Year,
                           Image = variantSeries.Image,
                           ParentType = targetMediaType,
                           SeasonNumber = seasonGroup.Key,
                           EpisodeNumber = fallbackEp.EpisodeNumber,
                           Size = fallbackEp.Size,
                           Quality = fallbackEp.Quality,
                           ReleaseType = fallbackEp.ReleaseType,
                           Codec = fallbackEp.Codec,
                           AudioLanguages = [.. fallbackEp.AudioLanguages],
                           Subtitles = [.. fallbackEp.Subtitles],
                           Links = [.. fallbackEp.Links]
                        });
                     }
                  }
               }
               variantSeries.Seasons.Add(season);
            }

            variants.Add(variantSeries);
         }
      }

      // Agréger les SeriesMedia pré-existants par profil de déclinaison (qualité, release, langues, codec, isMulti)
      if (existingSeries.Count > 0) {
         var seriesSignatures = existingSeries.GroupBy(s => (
            s.Quality,
            s.ReleaseType,
            s.Codec,
            s.IsMulti,
            AudioLangs: string.Join(",", s.AudioLanguages.OrderBy(x => x)),
            Subs: string.Join(",", s.Subtitles.OrderBy(x => x))
         ));

         var allKnownSeasonNumbers = existingSeries
            .SelectMany(s => s.Seasons)
            .Select(s => s.Number)
            .Distinct()
            .OrderBy(n => n)
            .ToList();

         if (allKnownSeasonNumbers.Count == 0) {
            allKnownSeasonNumbers.Add(1);
         }

         foreach (var sigGroup in seriesSignatures) {
            var rep = sigGroup.First();
            SeriesMedia variantSeries = targetMediaType == MediaType.Anime
               ? new AnimeMedia { Title = items[0].Title }
               : new SeriesMedia { Title = items[0].Title };

            variantSeries.Title = items[0].Title;
            variantSeries.SourceName = rep.SourceName;
            variantSeries.SourceId = rep.SourceId;
            variantSeries.Year = existingSeries.Where(i => i.Year.HasValue && i.Year.Value >= 1900).MinBy(i => i.Year)?.Year;
            variantSeries.Image = existingSeries.FirstOrDefault(i => !string.IsNullOrEmpty(i.Image))?.Image;
            variantSeries.Description = existingSeries.FirstOrDefault(i => !string.IsNullOrEmpty(i.Description))?.Description;
            variantSeries.Quality = rep.Quality;
            variantSeries.ReleaseType = rep.ReleaseType;
            variantSeries.Codec = rep.Codec;
            variantSeries.AudioLanguages = [.. rep.AudioLanguages];
            variantSeries.Subtitles = [.. rep.Subtitles];

            // Agréger les saisons couvertes par ce profil
            var allSeasonsInSig = sigGroup.SelectMany(s => s.Seasons).ToList();
            var seasonsByNumber = allSeasonsInSig.GroupBy(s => s.Number).ToDictionary(g => g.Key, g => g.ToList());

            foreach (var seasonNum in allKnownSeasonNumbers) {
               var matchedItem = existingSeries.FirstOrDefault(s => s.Seasons.Any(sn => sn.Number == seasonNum));
               int? seasonYear = matchedItem?.Seasons.FirstOrDefault(sn => sn.Number == seasonNum)?.Year
                  ?? matchedItem?.Year;
               string? seasonImage = matchedItem?.Seasons.FirstOrDefault(sn => sn.Number == seasonNum)?.Image
                  ?? matchedItem?.Image;

               if (seasonsByNumber.TryGetValue(seasonNum, out var matchedSeasons)) {
                  var firstWithSource = matchedSeasons.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s.SourceId));
                  var seasonInfo = new SeasonInfo {
                     Number = seasonNum,
                     SourceId = firstWithSource?.SourceId,
                     Year = firstWithSource?.Year ?? seasonYear,
                     Image = firstWithSource?.Image ?? seasonImage,
                     Episodes = matchedSeasons.SelectMany(s => s.Episodes).GroupBy(e => e.EpisodeNumber).Select(g => g.First()).ToList()
                  };
                  variantSeries.Seasons.Add(seasonInfo);
               } else {
                  // Fallback pour les saisons non présentes dans ce profil spécifique
                  var fallbackSeason = existingSeries.SelectMany(s => s.Seasons).FirstOrDefault(s => s.Number == seasonNum && !string.IsNullOrWhiteSpace(s.SourceId));
                  variantSeries.Seasons.Add(new SeasonInfo {
                     Number = seasonNum,
                     SourceId = fallbackSeason?.SourceId,
                     Year = fallbackSeason?.Year ?? seasonYear,
                     Image = fallbackSeason?.Image ?? seasonImage
                  });
               }
            }

            // S'assurer que le SourceId principal de la variante pointe vers la saison la plus basse disponible
            var lowestSeason = variantSeries.Seasons
               .OrderBy(s => s.Number)
               .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s.SourceId));
            if (lowestSeason != null) {
               variantSeries.SourceId = lowestSeason.SourceId!;
               if (!string.IsNullOrEmpty(lowestSeason.Image)) {
                  variantSeries.Image = lowestSeason.Image;
               }
            }

            variants.Add(variantSeries);
         }
      }

      if (variants.Count == 0) {
         return items[0];
      }

      // Trier les variantes selon les préférences utilisateur
      var sortedVariants = variants
         .OrderByDescending(v => CalculateVariantScore(v, prefs))
         .ToList();

      SeriesMedia best = sortedVariants[0];
      var allVariantsList = sortedVariants.Cast<MediaBase>().ToList();
      foreach (var v in sortedVariants) {
         v.Variants = allVariantsList;
      }
      return best;
   }

   private static string? ResolveEpisodeTitle(EpisodeMedia ep, string seriesTitle) {
      if (!string.IsNullOrWhiteSpace(ep.EpisodeTitle)) {
         return ep.EpisodeTitle;
      }
      if (!string.IsNullOrWhiteSpace(ep.Title) && !ep.Title.Equals(seriesTitle, StringComparison.OrdinalIgnoreCase)) {
         return ep.Title;
      }
      return null;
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

   public static bool IsSameVariant(MediaBase? a, MediaBase? b) {
      if (a == null || b == null) return false;
      if (ReferenceEquals(a, b)) return true;
      if (!string.IsNullOrEmpty(a.SourceId) && a.SourceId == b.SourceId) return true;
      if (a is VideoMedia va && b is VideoMedia vb) {
         bool sameQuality = va.Quality == vb.Quality ||
                            ((va.Quality == VideoQualityLevel.Unknown || va.Quality == VideoQualityLevel.SD) &&
                             (vb.Quality == VideoQualityLevel.Unknown || vb.Quality == VideoQualityLevel.SD));
         bool sameRelease = va.ReleaseType == vb.ReleaseType ||
                            va.ReleaseType == VideoReleaseType.Unknown ||
                            vb.ReleaseType == VideoReleaseType.Unknown;
         bool sameMulti = va.IsMulti == vb.IsMulti;
         bool sameSubtitles = va.Subtitles.Contains(SubtitleLanguage.French) == vb.Subtitles.Contains(SubtitleLanguage.French);
         bool sameAudio = (va.IsMulti && vb.IsMulti) ||
                          (va.AudioLanguages.Count == 0 && vb.AudioLanguages.Count == 0) ||
                          va.AudioLanguages.Any(l => vb.AudioLanguages.Contains(l));

         return sameQuality && sameRelease && sameMulti && sameSubtitles && sameAudio;
      }
      return a.SourceId == b.SourceId;
   }

   public static List<MediaBase> DeduplicateVariants(IEnumerable<MediaBase> variants) {
      List<MediaBase> result = [];
      foreach (var v in variants) {
         var existing = result.FirstOrDefault(r => IsSameVariant(r, v));
         if (existing != null) {
            if (existing is SeriesMedia exSeries && v is SeriesMedia vSeries) {
               foreach (var vs in vSeries.Seasons) {
                  var targetS = exSeries.Seasons.FirstOrDefault(s => s.Number == vs.Number);
                  if (targetS == null) {
                     exSeries.Seasons.Add(vs);
                  } else {
                     if (string.IsNullOrEmpty(targetS.SourceId) && !string.IsNullOrEmpty(vs.SourceId)) {
                        targetS.SourceId = vs.SourceId;
                     }
                     if (targetS.Episodes.Count == 0 && vs.Episodes.Count > 0) {
                        targetS.Episodes = vs.Episodes;
                     }
                     if (string.IsNullOrEmpty(targetS.Image) && !string.IsNullOrEmpty(vs.Image)) {
                        targetS.Image = vs.Image;
                     }
                     if (!targetS.Year.HasValue && vs.Year.HasValue) {
                        targetS.Year = vs.Year;
                     }
                     if (string.IsNullOrEmpty(targetS.Description) && !string.IsNullOrEmpty(vs.Description)) {
                        targetS.Description = vs.Description;
                     }
                  }
               }
               exSeries.Seasons = exSeries.Seasons.OrderBy(s => s.Number).ToList();
            }
            continue;
         }
         result.Add(v);
      }
      return result;
   }
}
