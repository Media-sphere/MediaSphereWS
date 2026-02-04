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
   [InlineData("Oppenheimer.2023.FRENCH.BDRip.x264.mkv", "Oppenheimer", 2023, false, new[] { AudioLanguage.VFF }, VideoQualityLevel.SD, new SubtitleLanguage[] { })] // Mais attention des fois ça peut être du VQF, il faut préviligier le VFF ou TRUEFRENCH pour être sur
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
      Assert.Equal(audioLanguages.OrderBy(x => x), result.AudioLanguages.OrderBy(x => x));
      Assert.Equal(expectedQuality, result.Quality);
      Assert.Equal(expectedSubs.OrderBy(x => x), result.Subtitles.OrderBy(x => x));
   }

   [Theory]
   [InlineData("Scum of the Brave S01E04 VOSTFR 1080p WEB x264 AAC -Tsundere-Raws (CR) (Yuusha no Kuzu)", "Scum of the Brave", 1, 4, null, false, new[] { AudioLanguage.VO }, VideoQualityLevel.HD_1080p, new[] { SubtitleLanguage.French })]
   [InlineData("Scum of the Brave S01E04 VOSTFR 720p WEB x264 AAC -Tsundere-Raws (CR) (Yuusha no Kuzu) ", "Scum of the Brave", 1, 4, null, false, new[] { AudioLanguage.VO }, VideoQualityLevel.HD_720p, new[] { SubtitleLanguage.French })]
   [InlineData("To Your Eternity S03E16 MULTi 1080p WEB x264 AAC -Tsundere-Raws (CR) (VF, FRENCH, VOSTFR, Fumetsu no Anata e Season 3, To Your Eternity Season 3)", "To Your Eternity", 3, 16, null, true, new[] { AudioLanguage.VO, AudioLanguage.VFF }, VideoQualityLevel.HD_1080p, new[] { SubtitleLanguage.French, SubtitleLanguage.English })]
   [InlineData("Tis Time for Torture, Princess 02x04 VOSTFR 1080p WEB x264 AAC -Tsundere-Raws (CR)", "Tis Time for Torture, Princess", 2, 4, null, false, new[] { AudioLanguage.VO }, VideoQualityLevel.HD_1080p, new[] { SubtitleLanguage.French })]

   public void ParseEpisodeMediaTitle_ShouldParseInfos(string rawTitle, string expectedTitle, int expectedSeasonNumber, int expectedEpisodeNumber, int? expectedYear, bool isMulti, ICollection<AudioLanguage> audioLanguages, VideoQualityLevel expectedQuality, ICollection<SubtitleLanguage> expectedSubs) {
      // Act   
      var result = _parser.ParseMediaTitle(rawTitle, MediaType.Episode);

      // Assert
      Assert.Equal(expectedTitle, result.Title);
      Assert.Equal(expectedYear, result.Year);
      Assert.Equal(expectedSeasonNumber, result.Season);
      Assert.Equal(expectedEpisodeNumber, result.Episode);
      Assert.Equal(isMulti, result.IsMulti);
      Assert.Equal(audioLanguages.OrderBy(x => x), result.AudioLanguages.OrderBy(x => x));
      Assert.Equal(expectedQuality, result.Quality);
      Assert.Equal(expectedSubs.OrderBy(x => x), result.Subtitles.OrderBy(x => x));
   }
}
