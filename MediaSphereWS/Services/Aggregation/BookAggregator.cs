using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereWS.Helpers;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services.Aggregation;

[RegisterSingleton]
public sealed class BookAggregator(IMediaPreferencesService preferencesService) : IMediaTypeAggregator {
   private readonly IMediaPreferencesService _preferencesService = preferencesService;

   public bool CanAggregate(MediaType mediaType) => mediaType == MediaType.Book;

   public IEnumerable<MediaBase> Aggregate(IEnumerable<MediaBase> sourceItems, MediaType mediaType) {
      List<MediaBase> results = [];
      var editionGroups = sourceItems.GroupBy(GetEditionGroupingKey);

      foreach (var group in editionGroups) {
         results.Add(BuildCanonicalBook(group));
      }

      return results;
   }

   private static string GetEditionGroupingKey(MediaBase media) {
      if (media is BookMedia book) {
         string? normalizedIsbn = NormalizeIsbn(book.Isbn);
         if (!string.IsNullOrEmpty(normalizedIsbn)) {
            return $"isbn:{normalizedIsbn}";
         }

         string title = StringSimilarityHelper.NormalizeTitle(book.Title);
         int year = book.Year is > 0 ? book.Year.Value : 0;
         string publisher = NormalizePart(book.Publisher);
         string edition = NormalizePart(book.Edition);
         return $"book:{title}|{year}|{publisher}|{edition}";
      }

      return $"other:{StringSimilarityHelper.NormalizeTitle(media.Title)}|{media.Year ?? 0}";
   }

   private static string? NormalizeIsbn(string? isbn) {
      if (string.IsNullOrWhiteSpace(isbn)) return null;
      string cleaned = new string(isbn.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
      return cleaned.Length is 10 or 13 ? cleaned : null;
   }

   private static string NormalizePart(string? value) =>
      string.IsNullOrWhiteSpace(value) ? string.Empty : StringSimilarityHelper.NormalizeTitle(value);

   private MediaBase BuildCanonicalBook(IEnumerable<MediaBase> group) {
      var sortedVariants = _preferencesService
         .SortByPreferences(group)
         .OrderByDescending(m => m is BookMedia b ? GetDefaultFormatPriority(b.Format) : 0)
         .ThenByDescending(m => !string.IsNullOrWhiteSpace(m.Image))
         .ThenByDescending(m => m.Year ?? 0)
         .ToList();

      var deduplicated = MediaAggregationService.DeduplicateVariants(sortedVariants);

      MediaBase best = deduplicated[0];

      // Enrichir le livre canonique avec les métadonnées disponibles sur les autres variantes si manquantes
      if (best is BookMedia bestBook) {
         var otherBooks = deduplicated.OfType<BookMedia>().Skip(1).ToList();
         if (string.IsNullOrWhiteSpace(bestBook.Image))
            bestBook.Image = otherBooks.FirstOrDefault(b => !string.IsNullOrWhiteSpace(b.Image))?.Image;
         if (string.IsNullOrWhiteSpace(bestBook.Author))
            bestBook.Author = otherBooks.FirstOrDefault(b => !string.IsNullOrWhiteSpace(b.Author))?.Author;
         if (string.IsNullOrWhiteSpace(bestBook.Description))
            bestBook.Description = otherBooks.FirstOrDefault(b => !string.IsNullOrWhiteSpace(b.Description))?.Description;
         if (!bestBook.Year.HasValue)
            bestBook.Year = otherBooks.FirstOrDefault(b => b.Year.HasValue)?.Year;
      }

      best.Variants = deduplicated;
      return best;
   }

   private static int GetDefaultFormatPriority(BookFormat format) => format switch {
      BookFormat.EPUB => 100,
      BookFormat.AZW3 => 90,
      BookFormat.MOBI => 85,
      BookFormat.CBZ => 80,
      BookFormat.CBR => 75,
      BookFormat.PDF => 70,
      BookFormat.DJVU => 60,
      BookFormat.FB2 => 55,
      BookFormat.DOCX => 50,
      BookFormat.RTF => 45,
      BookFormat.TXT => 40,
      BookFormat.CHM => 30,
      _ => 0
   };
}
