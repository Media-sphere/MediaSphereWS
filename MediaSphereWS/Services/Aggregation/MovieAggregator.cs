using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereWS.Helpers;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services.Aggregation;

[RegisterSingleton]
public sealed class MovieAggregator(IMediaPreferencesService preferencesService) : IMediaTypeAggregator {
   private readonly IMediaPreferencesService _preferencesService = preferencesService;

   public bool CanAggregate(MediaType mediaType) => mediaType == MediaType.Movie;

   public IEnumerable<MediaBase> Aggregate(IEnumerable<MediaBase> sourceItems, MediaType mediaType) {
      List<MediaBase> results = [];
      var titleGroups = sourceItems.GroupBy(m => StringSimilarityHelper.NormalizeTitle(m.Title));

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
               results.Add(BuildCanonicalMovie(subGroup));
            }
         } else {
            results.Add(BuildCanonicalMovie(titleGroup));
         }
      }

      return results;
   }

   private MediaBase BuildCanonicalMovie(IEnumerable<MediaBase> group) {
      var sortedVariants = _preferencesService.SortByPreferences(group).ToList();
      MediaBase best = sortedVariants[0];
      best.Variants = sortedVariants;
      return best;
   }
}
