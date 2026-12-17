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
         new SeriesAggregator(preferencesService)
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
}
