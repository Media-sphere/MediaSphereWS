using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereWS.Helpers;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services.Aggregation;

[RegisterSingleton]
public sealed class SeriesAggregator(IMediaPreferencesService preferencesService) : IMediaTypeAggregator {
   private readonly IMediaPreferencesService _preferencesService = preferencesService;

   public bool CanAggregate(MediaType mediaType) => mediaType is MediaType.Series or MediaType.Anime;

   public IEnumerable<MediaBase> Aggregate(IEnumerable<MediaBase> sourceItems, MediaType mediaType) {
      List<MediaBase> results = [];
      var titleGroups = sourceItems.GroupBy(m => StringSimilarityHelper.NormalizeTitle(m.Title));

      foreach (var titleGroup in titleGroups) {
         results.Add(BuildCanonicalSeries(titleGroup, mediaType));
      }

      return results;
   }

   private MediaBase BuildCanonicalSeries(IEnumerable<MediaBase> group, MediaType targetMediaType) {
      var items = group.ToList();
      if (items.Count == 0) throw new InvalidOperationException("Cannot build canonical series from empty group");

      var episodes = items.OfType<EpisodeMedia>().ToList();
      var existingSeries = items.OfType<SeriesMedia>().ToList();

      List<SeriesMedia> variants = [];

      if (episodes.Count > 0) {
         variants.AddRange(BuildVariantsFromEpisodes(items, episodes, targetMediaType));
      }

      if (existingSeries.Count > 0) {
         variants.AddRange(BuildVariantsFromSeries(items, existingSeries, targetMediaType));
      }

      if (variants.Count == 0) {
         return items[0];
      }

      var sortedVariants = _preferencesService.SortByPreferences(variants).ToList();

      SeriesMedia best = sortedVariants[0];
      var allVariantsList = sortedVariants.Cast<MediaBase>().ToList();
      foreach (var v in sortedVariants) {
         v.Variants = allVariantsList;
      }
      return best;
   }

   private List<SeriesMedia> BuildVariantsFromEpisodes(
      List<MediaBase> items,
      List<EpisodeMedia> episodes,
      MediaType targetMediaType) {
      List<SeriesMedia> variants = [];

      var signatureGroups = episodes.GroupBy(e => (
         e.Quality,
         e.ReleaseType,
         e.Codec,
         e.IsMulti,
         AudioLangs: string.Join(",", e.AudioLanguages.OrderBy(x => x)),
         Subs: string.Join(",", e.Subtitles.OrderBy(x => x))
      ));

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
               EpisodeMedia? sourceEp = epDict.TryGetValue(epNum, out var ep)
                  ? ep
                  : _preferencesService
                     .SortByPreferences(episodes.Where(e => e.SeasonNumber == seasonGroup.Key && e.EpisodeNumber == epNum))
                     .FirstOrDefault();

               if (sourceEp != null) {
                  season.Episodes.Add(new EpisodeMedia {
                     SourceId = sourceEp.SourceId,
                     SourceName = sourceEp.SourceName,
                     Title = variantSeries.Title,
                     EpisodeTitle = ResolveEpisodeTitle(sourceEp, variantSeries.Title),
                     Year = variantSeries.Year,
                     Image = variantSeries.Image,
                     ParentType = targetMediaType,
                     SeasonNumber = seasonGroup.Key,
                     EpisodeNumber = sourceEp.EpisodeNumber,
                     Size = sourceEp.Size,
                     Quality = sourceEp.Quality,
                     ReleaseType = sourceEp.ReleaseType,
                     Codec = sourceEp.Codec,
                     AudioLanguages = [.. sourceEp.AudioLanguages],
                     Subtitles = [.. sourceEp.Subtitles],
                     Links = [.. sourceEp.Links]
                  });
               }
            }
            variantSeries.Seasons.Add(season);
         }

         variants.Add(variantSeries);
      }

      return variants;
   }

   private static List<SeriesMedia> BuildVariantsFromSeries(
      List<MediaBase> items,
      List<SeriesMedia> existingSeries,
      MediaType targetMediaType) {
      List<SeriesMedia> variants = [];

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
               variantSeries.Seasons.Add(new SeasonInfo {
                  Number = seasonNum,
                  SourceId = firstWithSource?.SourceId,
                  Year = firstWithSource?.Year ?? seasonYear,
                  Image = firstWithSource?.Image ?? seasonImage,
                  Episodes = matchedSeasons.SelectMany(s => s.Episodes).GroupBy(e => e.EpisodeNumber).Select(g => g.First()).ToList()
               });
            } else {
               var fallbackSeason = existingSeries.SelectMany(s => s.Seasons).FirstOrDefault(s => s.Number == seasonNum && !string.IsNullOrWhiteSpace(s.SourceId));
               variantSeries.Seasons.Add(new SeasonInfo {
                  Number = seasonNum,
                  SourceId = fallbackSeason?.SourceId,
                  Year = fallbackSeason?.Year ?? seasonYear,
                  Image = fallbackSeason?.Image ?? seasonImage
               });
            }
         }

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

      return variants;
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
}
