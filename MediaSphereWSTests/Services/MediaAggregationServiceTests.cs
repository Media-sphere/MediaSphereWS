using System.Text.Json;
using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereWS.Services.Aggregation;
using MediaSphereWS.Services.Preferences;
using MediaSphereWS.Tests.Fixtures;

namespace MediaSphereWS.Tests.Services;

public class MediaAggregationServiceTests {
   private static MediaAggregationService CreateAggregationService() {
      var settingsService = new FakeSettingsService();
      var preferencesService = new MediaPreferencesService(settingsService, [new VideoPreferenceScorer()]);
      return new MediaAggregationService([
         new MovieAggregator(preferencesService),
         new SeriesAggregator(preferencesService),
         new BookAggregator(preferencesService)
      ]);
   }

   [Fact]
   public void Aggregate_RealSearchDataForSoloLeveling_ShouldAggregateIntoAnimeWithVariantsAndSeasons() {
      // Arrange
      var aggregationService = CreateAggregationService();

      // Charger les données réelles extraites d'une recherche Nyaa pour "Solo Leveling"
      string jsonPath = Path.Combine(AppContext.BaseDirectory, "Data", "SoloLevelingSearchResults.json");
      string json = File.ReadAllText(jsonPath);
      var searchResults = JsonSerializer.Deserialize<List<MediaBase>>(json);

      // Assert données chargées : On a bien des épisodes réels
      Assert.NotNull(searchResults);
      Assert.NotEmpty(searchResults);
      var episodes = searchResults.OfType<EpisodeMedia>().ToList();
      Assert.NotEmpty(episodes);
      Assert.All(episodes, ep => {
         Assert.Equal(MediaType.Anime, ep.Type);
         Assert.Equal(MediaType.Anime, ep.ParentType);
         Assert.True(ep.EpisodeNumber > 0 || ep.SeasonNumber > 0);
         Assert.NotEmpty(ep.Links);
      });

      // Act agrégation : Agréger les vrais résultats
      var aggregated = aggregationService.Aggregate(searchResults).ToList();

      // Assert agrégation :
      Assert.NotEmpty(aggregated);

      // Trouver le média canonique pour Solo Leveling
      var soloLeveling = aggregated
         .OfType<AnimeMedia>()
         .FirstOrDefault(m => m.Title.Contains("Solo Leveling", StringComparison.OrdinalIgnoreCase));

      Assert.NotNull(soloLeveling);
      Assert.Equal(MediaType.Anime, soloLeveling.Type);

      // Doit posséder au moins une saison avec des épisodes
      Assert.NotEmpty(soloLeveling.Seasons);
      var season1 = soloLeveling.Seasons.FirstOrDefault(s => s.Number == 1) ?? soloLeveling.Seasons[0];
      Assert.NotEmpty(season1.Episodes);

      // Doit avoir généré des variantes de déclinaison (qualités/releases différentes trouvées)
      Assert.NotEmpty(soloLeveling.Variants);

      // Vérifier que chaque épisode dans la saison est directement un EpisodeMedia prêt à télécharger
      var firstEp = season1.Episodes[0];
      Assert.NotNull(firstEp);
      Assert.Equal(MediaType.Anime, firstEp.Type);
      Assert.Equal(MediaType.Anime, firstEp.ParentType);
      Assert.NotEmpty(firstEp.Links);
      Assert.True(firstEp.EpisodeNumber > 0);
      Assert.Equal(season1.Number, firstEp.SeasonNumber);

      // Le titre du média de l'épisode est le titre de la série (sans SxxExx incrusté)
      Assert.Equal(soloLeveling.Title, firstEp.Title);
      Assert.DoesNotContain("S0", firstEp.Title);
   }

   [Fact]
   public void Aggregate_SeriesWithMultipleSeasonsAndQualities_ShouldGroupIntoSignaturesAndNotDuplicateVariants() {
      var aggregationService = CreateAggregationService();

      // Simuler 8 saisons de Game of Thrones (différentes années: 2011 à 2018), chacune disponible en 3 qualités (UHD, FHD, HD) = 24 résultats
      List<MediaBase> searchResults = [];
      for (int season = 1; season <= 8; season++) {
         int year = 2010 + season;
         searchResults.Add(new SeriesMedia {
            Title = "Game of Thrones",
            SourceId = $"?p=serie&id={100 + season}-got-s{season}-uhd",
            SourceName = "Wawacity",
            Year = year,
            Quality = VideoQualityLevel.UHD,
            ReleaseType = VideoReleaseType.BluRay,
            AudioLanguages = [AudioLanguage.VF, AudioLanguage.VO],
            Seasons = [new SeasonInfo { Number = season, SourceId = $"?p=serie&id={100 + season}-got-s{season}-uhd" }]
         });
         searchResults.Add(new SeriesMedia {
            Title = "Game of Thrones",
            SourceId = $"?p=serie&id={200 + season}-got-s{season}-fhd",
            SourceName = "Wawacity",
            Year = year,
            Quality = VideoQualityLevel.FHD,
            ReleaseType = VideoReleaseType.Light,
            AudioLanguages = [AudioLanguage.VF],
            Seasons = [new SeasonInfo { Number = season, SourceId = $"?p=serie&id={200 + season}-got-s{season}-fhd" }]
         });
         searchResults.Add(new SeriesMedia {
            Title = "Game of Thrones",
            SourceId = $"?p=serie&id={300 + season}-got-s{season}-hd",
            SourceName = "Wawacity",
            Year = year,
            Quality = VideoQualityLevel.HD,
            ReleaseType = VideoReleaseType.Rip,
            AudioLanguages = [AudioLanguage.VO],
            Subtitles = [SubtitleLanguage.French],
            Seasons = [new SeasonInfo { Number = season, SourceId = $"?p=serie&id={300 + season}-got-s{season}-hd" }]
         });
      }

      // Act
      var aggregated = aggregationService.Aggregate(searchResults).ToList();

      // Assert
      Assert.Single(aggregated); // 1 seule série affichée en résultat de recherche
      var canonical = Assert.IsAssignableFrom<SeriesMedia>(aggregated[0]);
      Assert.Equal("Game of Thrones", canonical.Title);
      Assert.Equal(2011, canonical.Year); // L'année la plus ancienne (début de la série)
      
      // Il doit y avoir 3 variantes de qualité (UHD, FHD, HD), et NON 24 !
      Assert.Equal(3, canonical.Variants.Count);

      // La variante canonique doit avoir les 8 saisons
      Assert.Equal(8, canonical.Seasons.Count);
      Assert.All(canonical.Seasons, s => {
         Assert.False(string.IsNullOrWhiteSpace(s.SourceId));
      });
   }

   [Fact]
   public void Aggregate_BooksWithDifferentFormats_ShouldGroupIntoVariantsAndPreferEpub() {
      var aggregationService = CreateAggregationService();

      List<MediaBase> books = [
         new BookMedia {
            SourceName = "LibGen",
            SourceId = "md5-pdf-1",
            Title = "Dune",
            Author = "Frank Herbert",
            Language = "French",
            Format = BookFormat.PDF,
            RawFormat = "pdf",
            Size = "2.4 MB"
         },
         new BookMedia {
            SourceName = "LibGen",
            SourceId = "md5-epub-1",
            Title = "Dune",
            Author = "Frank Herbert",
            Language = "French",
            Format = BookFormat.EPUB,
            RawFormat = "epub",
            Size = "780 kB",
            Image = "https://libgen.li/cover.jpg"
         },
         new BookMedia {
            SourceName = "LibGen",
            SourceId = "md5-epub-dup",
            Title = "Dune",
            Author = "Frank Herbert",
            Language = "French",
            Format = BookFormat.EPUB,
            RawFormat = "epub",
            Size = "790 kB"
         },
         new BookMedia {
            SourceName = "LibGen",
            SourceId = "md5-mobi-1",
            Title = "Dune",
            Author = "Frank Herbert",
            Language = "French",
            Format = BookFormat.MOBI,
            RawFormat = "mobi",
            Size = "950 kB"
         },
         new BookMedia {
            SourceName = "LibGen",
            SourceId = "md5-epub-en",
            Title = "Dune",
            Author = "Frank Herbert",
            Language = "English",
            Format = BookFormat.EPUB,
            RawFormat = "epub",
            Size = "810 kB"
         }
      ];

      var aggregated = aggregationService.Aggregate(books).ToList();

      BookMedia canonical = Assert.IsType<BookMedia>(Assert.Single(aggregated));
      Assert.Equal("Dune", canonical.Title);
      Assert.Equal(BookFormat.EPUB, canonical.Format);

      // 4 variantes distinctes : EPUB (FR), MOBI (FR), PDF (FR), EPUB (EN) — le doublon EPUB FR est dédupliqué
      var variants = canonical.Variants.OfType<BookMedia>().ToList();
      Assert.Equal(4, variants.Count);
      Assert.Contains(variants, v => v.Format == BookFormat.EPUB && v.Language == "French");
      Assert.Contains(variants, v => v.Format == BookFormat.MOBI && v.Language == "French");
      Assert.Contains(variants, v => v.Format == BookFormat.PDF && v.Language == "French");
      Assert.Contains(variants, v => v.Format == BookFormat.EPUB && v.Language == "English");
   }

   [Fact]
   public void Aggregate_BooksWithDifferentEditionsOrIsbns_ShouldStaySeparate() {
      var aggregationService = CreateAggregationService();

      List<MediaBase> books = [
         // Même ISBN -> doivent être agrégés (EPUB + PDF)
         new BookMedia {
            SourceName = "LibGen",
            SourceId = "md5-ed1-epub",
            Title = "Dune",
            Isbn = "978-2-266-15548-9",
            Year = 2005,
            Language = "French",
            Format = BookFormat.EPUB
         },
         new BookMedia {
            SourceName = "LibGen",
            SourceId = "md5-ed1-pdf",
            Title = "Dune (Édition Pocket)",
            Isbn = "9782266155489",
            Year = 2005,
            Language = "French",
            Format = BookFormat.PDF
         },
         // ISBN différent -> édition distincte
         new BookMedia {
            SourceName = "LibGen",
            SourceId = "md5-ed2-epub",
            Title = "Dune",
            Isbn = "9782221249499",
            Year = 2020,
            Language = "French",
            Format = BookFormat.EPUB
         },
         // Sans ISBN, année différente -> édition distincte
         new BookMedia {
            SourceName = "LibGen",
            SourceId = "md5-noisbn-1984",
            Title = "Dune",
            Year = 1984,
            Publisher = "Robert Laffont",
            Language = "French",
            Format = BookFormat.EPUB
         },
         new BookMedia {
            SourceName = "LibGen",
            SourceId = "md5-noisbn-2021",
            Title = "Dune",
            Year = 2021,
            Publisher = "Robert Laffont",
            Language = "French",
            Format = BookFormat.EPUB
         }
      ];

      var aggregated = aggregationService.Aggregate(books).OfType<BookMedia>().ToList();

      // 4 éditions distinctes : ISBN 9782266155489 (2 variantes), ISBN 9782221249499, 1984, 2021
      Assert.Equal(4, aggregated.Count);

      var pocketEdition = Assert.Single(aggregated, b => b.Isbn == "978-2-266-15548-9" || b.Isbn == "9782266155489");
      Assert.Equal(2, pocketEdition.Variants.Count);
      Assert.Equal(BookFormat.EPUB, pocketEdition.Format);
   }
}
