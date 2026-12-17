using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Services.Aggregation;

namespace MediaSphereWS.Services;

[RegisterTransient]
public class SourcePluginService(IEnumerable<ISourcePlugin> sourcePlugins, IMediaAggregationService aggregationService) : ISourcePluginService {
   private readonly IEnumerable<ISourcePlugin> _sourcePlugins = sourcePlugins;
   private readonly IMediaAggregationService _aggregationService = aggregationService;

   public IEnumerable<string> GetAvailableSearchSources(MediaType type) {
      return _sourcePlugins
          .Where(p => p.IsReady && p.GetSupportedMediaTypes().Contains(type) && p.CanSearch(type))
          .Select(p => p.Name);
   }

   public async Task<IEnumerable<MediaBase>> SearchSourceAsync(string sourceName, string query, MediaType type) {
      if (string.IsNullOrWhiteSpace(query)) {
         return [];
      }

      ISourcePlugin? plugin = _sourcePlugins.FirstOrDefault(p => p.Name == sourceName);
      if (plugin == null || !plugin.IsReady || !plugin.GetSupportedMediaTypes().Contains(type) || !plugin.CanSearch(type)) {
         return [];
      }

      var rawResults = await plugin.SearchAsync(query, type);
      var aggregated = _aggregationService.Aggregate(rawResults);
      return _aggregationService.SortByRelevance(aggregated, query).ToList();
   }

   public async Task<IEnumerable<MediaBase>> GetLatestMediaAsync(MediaType type) {
      IEnumerable<Task<IEnumerable<MediaBase>>> tasks = _sourcePlugins
          .Where(p => p.IsReady && p.GetSupportedMediaTypes().Contains(type) && p.CanGetLatests(type))
          .Select(p => p.GetLatestsAsync(type));

      IEnumerable<IEnumerable<MediaBase>> results = await Task.WhenAll(tasks);
      var allResults = results.SelectMany(r => r);

      return _aggregationService.Aggregate(allResults);
   }

   public async Task<MediaBase> GetMediaDetailsAsync(MediaBase media) {
      ISourcePlugin? plugin = _sourcePlugins.FirstOrDefault(p => p.Name == media.SourceName);
      if (plugin == null || !plugin.IsReady) {
         return media;
      }

      return await plugin.GetMediaDetailsAsync(media);
   }

   // TODO: Refactoriser cette méthode pour extraire la logique d'agrégation et de résolution des saisons/variantes hors de SourcePluginService.
   public async Task<SeriesMedia> GetSeasonDetailsAsync(SeriesMedia series, int seasonNumber) {
      var targetSeason = series.Seasons.FirstOrDefault(s => s.Number == seasonNumber);
      if (targetSeason == null) {
         return series;
      }

      if (string.IsNullOrWhiteSpace(targetSeason.SourceId)) {
         var knownSourceId = series.Variants.OfType<SeriesMedia>()
            .SelectMany(v => v.Seasons)
            .FirstOrDefault(s => s.Number == seasonNumber && !string.IsNullOrWhiteSpace(s.SourceId))?.SourceId;

         if (!string.IsNullOrWhiteSpace(knownSourceId)) {
            targetSeason.SourceId = knownSourceId;
         } else {
            return series;
         }
      }

      if (targetSeason.Episodes.Count > 0) {
         return series;
      }

      ISourcePlugin? plugin = _sourcePlugins.FirstOrDefault(p => p.Name == series.SourceName);
      if (plugin == null || !plugin.IsReady) {
         return series;
      }

      SeriesMedia requestMedia = series is AnimeMedia
         ? new AnimeMedia { Title = series.Title }
         : new SeriesMedia { Title = series.Title };

      requestMedia.SourceId = targetSeason.SourceId;
      requestMedia.SourceName = series.SourceName;
      requestMedia.Year = targetSeason.Year ?? series.Year;
      requestMedia.Image = targetSeason.Image ?? series.Image;
      if (series is VideoMedia vm && requestMedia is VideoMedia rm) {
         rm.Quality = vm.Quality;
         rm.ReleaseType = vm.ReleaseType;
         rm.Codec = vm.Codec;
         rm.AudioLanguages = [.. vm.AudioLanguages];
         rm.Subtitles = [.. vm.Subtitles];
      }
      requestMedia.Seasons.Add(new SeasonInfo {
         Number = seasonNumber,
         SourceId = targetSeason.SourceId,
         Year = targetSeason.Year,
         Image = targetSeason.Image,
         Description = targetSeason.Description
      });

      var detailed = await plugin.GetMediaDetailsAsync(requestMedia);
      if (detailed is SeriesMedia detailedSeries) {
         // Si la page chargée ne correspond pas à la déclinaison voulue (ex: lien de saison Wawacity
         // pointant vers une autre qualité), vérifier si la page liste la variante exacte
         if (!MediaAggregationService.IsSameVariant(series, detailedSeries) &&
             detailedSeries.Variants != null && detailedSeries.Variants.Count > 0) {
            var matchingVariant = detailedSeries.Variants.FirstOrDefault(v => MediaAggregationService.IsSameVariant(series, v));
            if (matchingVariant != null && !string.IsNullOrWhiteSpace(matchingVariant.SourceId) &&
                matchingVariant.SourceId != targetSeason.SourceId) {
               targetSeason.SourceId = matchingVariant.SourceId;
               requestMedia.SourceId = matchingVariant.SourceId;
               requestMedia.Seasons.Clear();
               requestMedia.Seasons.Add(new SeasonInfo {
                  Number = seasonNumber,
                  SourceId = matchingVariant.SourceId
               });
               var refetched = await plugin.GetMediaDetailsAsync(requestMedia);
               if (refetched is SeriesMedia correctRefetched) {
                  detailedSeries = correctRefetched;
               }
            }
         }

         var loadedSeason = detailedSeries.Seasons.FirstOrDefault(s => s.Number == seasonNumber)
            ?? detailedSeries.Seasons.FirstOrDefault(s => s.Episodes.Count > 0)
            ?? detailedSeries.Seasons.FirstOrDefault();

         if (loadedSeason != null && loadedSeason.Episodes.Count > 0) {
            targetSeason.Episodes = loadedSeason.Episodes;
         }

         if (!string.IsNullOrEmpty(detailedSeries.Image)) {
            targetSeason.Image = detailedSeries.Image;
            series.Image = detailedSeries.Image;
         }

         if (!string.IsNullOrEmpty(detailedSeries.Size)) {
            series.Size = detailedSeries.Size;
         }

         if (detailedSeries.Year.HasValue && detailedSeries.Year.Value > 0) {
            targetSeason.Year = detailedSeries.Year.Value;
         }

         if (!string.IsNullOrWhiteSpace(detailedSeries.Description)) {
            targetSeason.Description = detailedSeries.Description;
            if (string.IsNullOrWhiteSpace(series.Description)) {
               series.Description = detailedSeries.Description;
            }
         }

         foreach (var discovered in detailedSeries.Seasons) {
            var existing = series.Seasons.FirstOrDefault(s => s.Number == discovered.Number);
            if (existing == null) {
               series.Seasons.Add(discovered);
            } else {
               if (string.IsNullOrEmpty(existing.SourceId) && !string.IsNullOrEmpty(discovered.SourceId)) {
                  existing.SourceId = discovered.SourceId;
               }
               if (existing.Number == seasonNumber && existing.Episodes.Count == 0 && discovered.Episodes.Count > 0) {
                  existing.Episodes = discovered.Episodes;
               }
               if (string.IsNullOrEmpty(existing.Image) && !string.IsNullOrEmpty(discovered.Image)) {
                  existing.Image = discovered.Image;
               }
               if (!existing.Year.HasValue && discovered.Year.HasValue) {
                  existing.Year = discovered.Year;
               }
               if (string.IsNullOrEmpty(existing.Description) && !string.IsNullOrEmpty(discovered.Description)) {
                  existing.Description = discovered.Description;
               }
            }
         }

         if (detailedSeries.Variants != null && detailedSeries.Variants.Count > 0) {
            foreach (var dv in detailedSeries.Variants) {
               var match = series.Variants.FirstOrDefault(v => MediaAggregationService.IsSameVariant(v, dv));
               if (match is SeriesMedia matchSeries && dv is SeriesMedia dvSeries) {
                  foreach (var dvs in dvSeries.Seasons) {
                     var targetS = matchSeries.Seasons.FirstOrDefault(s => s.Number == dvs.Number);
                     if (targetS == null) {
                        matchSeries.Seasons.Add(dvs);
                     } else if (!string.IsNullOrEmpty(dvs.SourceId) && dvs.Number == seasonNumber) {
                        targetS.SourceId = dvs.SourceId;
                     }
                  }
                  matchSeries.Seasons = matchSeries.Seasons.OrderBy(s => s.Number).ToList();
               }
            }
         }

         series.Seasons = series.Seasons.OrderBy(s => s.Number).ToList();
      }

      return series;
   }
}
