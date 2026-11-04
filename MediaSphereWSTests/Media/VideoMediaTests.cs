using MediaSphereCore.Enums;
using MediaSphereCore.Media.Video;

namespace MediaSphereWS.Tests.Media;

public class VideoMediaTests {
   [Fact]
   public void IsMulti_WithSingleAudioLanguage_ShouldReturnFalse() {
      // Arrange
      var movie = new MovieMedia {
         Title = "Inception",
         AudioLanguages = [AudioLanguage.VO]
      };

      // Assert
      Assert.False(movie.IsMulti);
   }

   [Fact]
   public void IsMulti_WithNoAudioLanguages_ShouldReturnFalse() {
      // Arrange
      var episode = new EpisodeMedia {
         Title = "Solo Leveling",
         AudioLanguages = []
      };

      // Assert
      Assert.False(episode.IsMulti);
   }

   [Fact]
   public void IsMulti_WithMultipleAudioLanguages_ShouldReturnTrue() {
      // Arrange
      var anime = new AnimeMedia {
         Title = "Solo Leveling",
         AudioLanguages = [AudioLanguage.VO, AudioLanguage.VF]
      };

      // Assert
      Assert.True(anime.IsMulti);
   }

   [Fact]
   public void EpisodeMedia_Type_ShouldInheritFromParentType() {
      var animeEp = new EpisodeMedia {
         Title = "Solo Leveling",
         ParentType = MediaType.Anime
      };
      Assert.Equal(MediaType.Anime, animeEp.Type);

      var seriesEp = new EpisodeMedia {
         Title = "Breaking Bad",
         ParentType = MediaType.Series
      };
      Assert.Equal(MediaType.Series, seriesEp.Type);
   }

   [Fact]
   public void SeriesMedia_Size_WithoutEpisodes_ShouldReturnExplicitOrNull() {
      var series = new SeriesMedia { Title = "Test Series" };
      Assert.Null(series.Size);

      series.Size = "1.5 Go";
      Assert.Equal("1.5 Go", series.Size);
   }

   [Fact]
   public void SeriesMedia_Size_WithEpisodes_ShouldReturnSeasonSizeNotCumulateAll() {
      var s1 = new SeasonInfo {
         Number = 1,
         Episodes = [
            new EpisodeMedia { Title = "GoT", SeasonNumber = 1, EpisodeNumber = 1, Size = "512 Mo" },
            new EpisodeMedia { Title = "GoT", SeasonNumber = 1, EpisodeNumber = 2, Size = "512 Mo" }
         ]
      };
      var s2 = new SeasonInfo {
         Number = 2,
         Episodes = [
            new EpisodeMedia { Title = "GoT", SeasonNumber = 2, EpisodeNumber = 1, Size = "1.5 Go" }
         ]
      };
      var series = new SeriesMedia {
         Title = "Game of Thrones",
         Seasons = [ s1, s2 ]
      };

      Assert.Equal("1 Go", s1.Size);
      Assert.Equal("1.5 Go", s2.Size);
      // series.Size returns the size of the first season with episodes without cumulating all seasons together
      Assert.Equal("1 Go", series.Size);
   }
}
