using MediaSphereWS.Services;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Links;
using MediaSphereCore.Services;

namespace MediaSphereWS.Tests;

public class VideoMediaInfoParserServiceTests {
   private readonly IVideoMediaInfoParserService _parser = new VideoMediaInfoParserService();

   [Theory]
   // J'en rajouterais d'autres au fur et à mesure
   // Quand un film est multi, on est sur que il y a forcément les sous-tritres dans les deux langues
   [InlineData("Hamnet.2025.MULTi.VFQ.2160p.HDR.DV.WEB-DL.H265-Slay3R.mkv", "Hamnet", 2025, true, new[] { AudioLanguage.VQF, AudioLanguage.VO }, VideoQualityLevel.UHD_4K, new[] { SubtitleLanguage.French, SubtitleLanguage.English })]
   [InlineData("Hamnet.2025.MULTi.VFQ.1080p.WEB-DL.H264-Slay3R.mkv", "Hamnet", 2025, true, new[] { AudioLanguage.VQF, AudioLanguage.VO }, VideoQualityLevel.HD_1080p, new[] { SubtitleLanguage.French, SubtitleLanguage.English })]
   [InlineData("Hamnet.2025.Multi.Vfq.720P.WEBRIP.mkv", "Hamnet", 2025, true, new[] { AudioLanguage.VQF, AudioLanguage.VO }, VideoQualityLevel.HD_720p, new[] { SubtitleLanguage.French, SubtitleLanguage.English })]
   [InlineData("Hamnet.2025.Multi.Vfq.WEBRIP.mp4", "Hamnet", 2025, true, new[] { AudioLanguage.VQF, AudioLanguage.VO }, VideoQualityLevel.SD, new[] { SubtitleLanguage.French, SubtitleLanguage.English })]
   [InlineData("Oppenheimer.2023.FRENCH.BDRip.x264.mkv", "Oppenheimer", 2023, false, new[] { AudioLanguage.VFF }, VideoQualityLevel.SD, new SubtitleLanguage[] {})] // Mais attention des fois ça peut être du VQF, il faut préviligier le VFF ou TRUEFRENCH pour être sur
   [InlineData("Oppenheimer.2023.MULTi.VFF.HDR.2160p.WEB.H265-FW.mkv", "Oppenheimer", 2023, true, new[] { AudioLanguage.VFF, AudioLanguage.VO }, VideoQualityLevel.UHD_4K, new[] { SubtitleLanguage.French, SubtitleLanguage.English })]
   [InlineData("Oppenheimer.2023.FANSUB.VOSTFR.BDRip.H264.mkv", "Oppenheimer", 2023, false, new[] { AudioLanguage.VO }, VideoQualityLevel.SD, new[] { SubtitleLanguage.French })]
   [InlineData("Jurassic.World.Rebirth.2025.MULTi.VFF.SDR.2160p.WEBrip.EAC3.5.1.x265-TyHD.mkv", "Jurassic World Rebirth", 2025, true, new[] { AudioLanguage.VFF, AudioLanguage.VO }, VideoQualityLevel.UHD_4K, new[] { SubtitleLanguage.French, SubtitleLanguage.English })]
   public void ParseMovieMediaTitle_ShouldParseInfos(string rawTitle, string expectedTitle, int? expectedYear, bool isMulti, ICollection<AudioLanguage> audioLanguages, VideoQualityLevel expectedQuality, ICollection<SubtitleLanguage> expectedSubs) {
      // Act
      var result = _parser.ParseMediaTitle(rawTitle, MediaType.Movie);

      // Assert
      Assert.Equal(expectedTitle, result.Title);
      Assert.Equal(expectedYear, result.Year);
      Assert.Equal(isMulti, result.IsMulti);
      Assert.Equal(audioLanguages, result.AudioLanguages);
      Assert.Equal(expectedQuality, result.Quality);
      Assert.Equal(expectedSubs, result.Subtitles);
   }
}
