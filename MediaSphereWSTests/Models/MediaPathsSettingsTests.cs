using MediaSphereCore.Enums;
using MediaSphereWS.Models;

namespace MediaSphereWS.Tests.Models;

public class MediaPathsSettingsTests {
   [Fact]
   public void GetPath_DefaultValues_ShouldResolveRelativeToBaseDirectory() {
      var settings = new MediaPathsSettings();

      string expectedMovies = Path.GetFullPath("./Data/Medias/Movies", AppContext.BaseDirectory);
      string expectedSeries = Path.GetFullPath("./Data/Medias/Series", AppContext.BaseDirectory);
      string expectedBooks = Path.GetFullPath("./Data/Medias/Books", AppContext.BaseDirectory);
      string expectedVideos = Path.GetFullPath("./Data/Medias/Videos", AppContext.BaseDirectory);

      Assert.Equal(expectedMovies, settings.GetPath(MediaType.Movie));
      Assert.Equal(expectedSeries, settings.GetPath(MediaType.Series));
      Assert.Equal(expectedSeries, settings.GetPath(MediaType.Episode));
      Assert.Equal(expectedBooks, settings.GetPath(MediaType.Book));
      Assert.Equal(expectedVideos, settings.GetPath(MediaType.Video));
   }

   [Fact]
   public void GetPath_AbsoluteCustomPath_ShouldReturnCustomPathAsIs() {
      string customMovies = Path.Combine(Path.GetTempPath(), "MediaSphereCustomMovies");
      var settings = new MediaPathsSettings { Movies = customMovies };

      Assert.Equal(customMovies, settings.GetPath(MediaType.Movie));
   }

   [Fact]
   public void GetPath_EmptyCustomPath_ShouldThrowInvalidOperationException() {
      var settings = new MediaPathsSettings { Books = "   " };

      Assert.Throws<InvalidOperationException>(() => settings.GetPath(MediaType.Book));
   }

   [Fact]
   public void GetPath_UnsupportedMediaType_ShouldThrowNotSupportedException() {
      var settings = new MediaPathsSettings();

      Assert.Throws<NotSupportedException>(() => settings.GetPath((MediaType)999));
   }
}
