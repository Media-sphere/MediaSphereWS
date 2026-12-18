using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;
using MediaSphereWS.Helpers;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services.Aggregation;

[RegisterSingleton]
public sealed class MediaAggregationService(IEnumerable<IMediaTypeAggregator> aggregators) : IMediaAggregationService {
   private readonly IReadOnlyList<IMediaTypeAggregator> _aggregators = aggregators.ToList();

   public IEnumerable<MediaBase> Aggregate(IEnumerable<MediaBase> mediaItems) {
      if (!mediaItems.Any()) return [];

      List<MediaBase> aggregatedResults = [];

      // Partitionner par SourceName et MediaType effectif
      var sourceGroups = mediaItems.GroupBy(m => (m.SourceName, GetEffectiveMediaType(m)));

      foreach (var sourceGroup in sourceGroups) {
         var (_, mediaType) = sourceGroup.Key;
         IMediaTypeAggregator? aggregator = _aggregators.FirstOrDefault(a => a.CanAggregate(mediaType));

         if (aggregator is not null) {
            aggregatedResults.AddRange(aggregator.Aggregate(sourceGroup, mediaType));
         } else {
            // Fallback pour les types sans agrégateur dédié (musique, livres, logiciels...)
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

      string normQuery = StringSimilarityHelper.NormalizeTitle(query);

      return mediaItems.OrderByDescending(m => {
         string normTitle = StringSimilarityHelper.NormalizeTitle(m.Title);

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
         double levScore = StringSimilarityHelper.CalculateLevenshteinSimilarity(normQuery, normTitle) * 100.0;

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
      if (a is BookMedia ba && b is BookMedia bb) {
         bool sameFormat = ba.Format != BookFormat.Unknown && bb.Format != BookFormat.Unknown
            ? ba.Format == bb.Format
            : string.Equals(ba.RawFormat, bb.RawFormat, StringComparison.OrdinalIgnoreCase);

         bool sameLanguage = (string.IsNullOrWhiteSpace(ba.Language) && string.IsNullOrWhiteSpace(bb.Language)) ||
                             string.Equals(ba.Language, bb.Language, StringComparison.OrdinalIgnoreCase);

         return sameFormat && sameLanguage;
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
