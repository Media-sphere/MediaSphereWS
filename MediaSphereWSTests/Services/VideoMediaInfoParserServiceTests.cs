using MediaSphereWS.Services;
using MediaSphereCore.Services;
using MediaSphereCore.Enums;

namespace MediaSphereWS.Tests.Services;

public class VideoMediaInfoParserServiceTests {
   private readonly IVideoMediaInfoParserService _parser = new VideoMediaInfoParserService();

   [Theory]
   // J'en rajouterais d'autres au fur et à mesure
   // Quand un film est multi, on est sur que il y a forcément les sous-tritres dans les deux langues
   [InlineData("Hamnet.2025.MULTi.VFQ.2160p.HDR.DV.WEB-DL.H265-Slay3R.mkv", "Hamnet", 2025, true, new[] { AudioLanguage.VQF, AudioLanguage.VO }, VideoQualityLevel.UHD, new[] { SubtitleLanguage.French, SubtitleLanguage.English }, VideoCodec.H265, VideoReleaseType.WebDl)]
   [InlineData("Hamnet.2025.MULTi.VFQ.1080p.WEB-DL.H264-Slay3R.mkv", "Hamnet", 2025, true, new[] { AudioLanguage.VQF, AudioLanguage.VO }, VideoQualityLevel.FHD, new[] { SubtitleLanguage.French, SubtitleLanguage.English }, VideoCodec.H264, VideoReleaseType.WebDl)]
   [InlineData("Hamnet.2025.Multi.Vfq.720P.WEBRIP.mkv", "Hamnet", 2025, true, new[] { AudioLanguage.VQF, AudioLanguage.VO }, VideoQualityLevel.HD, new[] { SubtitleLanguage.French, SubtitleLanguage.English }, VideoCodec.Unknown, VideoReleaseType.Rip)]
   [InlineData("Hamnet.2025.Multi.Vfq.WEBRIP.mp4", "Hamnet", 2025, true, new[] { AudioLanguage.VQF, AudioLanguage.VO }, VideoQualityLevel.SD, new[] { SubtitleLanguage.French, SubtitleLanguage.English }, VideoCodec.Unknown, VideoReleaseType.Rip)]
   [InlineData("Oppenheimer.2023.FRENCH.BDRip.x264.mkv", "Oppenheimer", 2023, false, new[] { AudioLanguage.VF }, VideoQualityLevel.SD, new SubtitleLanguage[] { }, VideoCodec.H264, VideoReleaseType.Rip)] // Mais attention des fois ça peut être du VQF, il faut préviligier le VFF ou TRUEFRENCH pour être sur
   [InlineData("Oppenheimer.2023.MULTi.VFF.HDR.2160p.WEB.H265-FW.mkv", "Oppenheimer", 2023, true, new[] { AudioLanguage.VFF, AudioLanguage.VO }, VideoQualityLevel.UHD, new[] { SubtitleLanguage.French, SubtitleLanguage.English }, VideoCodec.H265, VideoReleaseType.Unknown)]
   [InlineData("Oppenheimer.2023.FANSUB.VOSTFR.BDRip.H264.mkv", "Oppenheimer", 2023, false, new[] { AudioLanguage.VO }, VideoQualityLevel.SD, new[] { SubtitleLanguage.French }, VideoCodec.H264, VideoReleaseType.Rip)]
   [InlineData("Jurassic.World.Rebirth.2025.MULTi.VFF.SDR.2160p.WEBrip.EAC3.5.1.x265-TyHD.mkv", "Jurassic World Rebirth", 2025, true, new[] { AudioLanguage.VFF, AudioLanguage.VO }, VideoQualityLevel.UHD, new[] { SubtitleLanguage.French, SubtitleLanguage.English }, VideoCodec.H265, VideoReleaseType.Rip)]
   [InlineData("La Femme de ménage [WEB-DL 4K] - MULTI (FRENCH)", "La Femme de ménage", null, true, new[] { AudioLanguage.VF, AudioLanguage.VO }, VideoQualityLevel.UHD, new[] { SubtitleLanguage.French, SubtitleLanguage.English }, VideoCodec.Unknown, VideoReleaseType.WebDl)]
   [InlineData("Worldbreaker [WEBRIP] - VOSTFR", "Worldbreaker", null, false, new[] { AudioLanguage.VO }, VideoQualityLevel.SD, new[] { SubtitleLanguage.French }, VideoCodec.Unknown, VideoReleaseType.Rip)]
   public void ParseMovieMediaTitle_ShouldParseInfos(string rawTitle, string expectedTitle, int? expectedYear, bool isMulti, ICollection<AudioLanguage> audioLanguages, VideoQualityLevel expectedQuality, ICollection<SubtitleLanguage> expectedSubs, VideoCodec expectedCodec,VideoReleaseType expectedReleaseType) {
      // Act
      var result = _parser.ParseMediaTitle(rawTitle, MediaType.Movie);

      // Assert
      Assert.Equal(expectedTitle, result.Title);
      Assert.Equal(expectedYear, result.Year);
      Assert.Equal(isMulti, result.IsMulti);
      Assert.Equal(audioLanguages.OrderBy(x => x), result.AudioLanguages.OrderBy(x => x));
      Assert.Equal(expectedQuality, result.Quality);
      Assert.Equal(expectedSubs.OrderBy(x => x), result.Subtitles.OrderBy(x => x));
      Assert.Equal(expectedCodec, result.Codec);
      Assert.Equal(expectedReleaseType, result.ReleaseType);
   }

   [Theory]
   [InlineData("Scum of the Brave S01E04 VOSTFR 1080p WEB x264 AAC -Tsundere-Raws (CR) (Yuusha no Kuzu)", "Scum of the Brave", 1, 4, null, false, new[] { AudioLanguage.VO }, VideoQualityLevel.FHD, new[] { SubtitleLanguage.French }, VideoCodec.H264)]
   [InlineData("Scum of the Brave S01E04 VOSTFR 720p WEB x264 AAC -Tsundere-Raws (CR) (Yuusha no Kuzu) ", "Scum of the Brave", 1, 4, null, false, new[] { AudioLanguage.VO }, VideoQualityLevel.HD, new[] { SubtitleLanguage.French }, VideoCodec.H264)]
   [InlineData("To Your Eternity S03E16 MULTi 1080p WEB x264 AAC -Tsundere-Raws (CR) (VF, FRENCH, VOSTFR, Fumetsu no Anata e Season 3, To Your Eternity Season 3)", "To Your Eternity", 3, 16, null, true, new[] { AudioLanguage.VO, AudioLanguage.VF }, VideoQualityLevel.FHD, new[] { SubtitleLanguage.French, SubtitleLanguage.English }, VideoCodec.H264)]
   [InlineData("Tis Time for Torture, Princess 02x04 VOSTFR 1080p WEB x264 AAC -Tsundere-Raws (CR)", "Tis Time for Torture, Princess", 2, 4, null, false, new[] { AudioLanguage.VO }, VideoQualityLevel.FHD, new[] { SubtitleLanguage.French }, VideoCodec.H264)]
   [InlineData("One Piece EP1180 SUBFRENCH 1080p CR WEB-DL AAC2.0 x264-Tsundere-Raws (VOSTFR)", "One Piece",1,1180,null,false, new[] { AudioLanguage.VO }, VideoQualityLevel.FHD, new[] { SubtitleLanguage.French }, VideoCodec.H264)]
   public void ParseEpisodeMediaTitle_ShouldParseInfos(string rawTitle, string expectedTitle, int expectedSeasonNumber, int expectedEpisodeNumber, int? expectedYear, bool isMulti, ICollection<AudioLanguage> audioLanguages, VideoQualityLevel expectedQuality, ICollection<SubtitleLanguage> expectedSubs, VideoCodec expectedCodec) {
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
      Assert.Equal(expectedCodec, result.Codec);
   }

   [Theory]
   [InlineData("Game of Thrones - Saison 2 [1080p] - MULTI (FRENCH)", "Game of Thrones", 2, VideoQualityLevel.FHD, true)]
   [InlineData("Game of Thrones Saison 1", "Game of Thrones", 1, VideoQualityLevel.Unknown, false)]
   [InlineData("Breaking Bad Season 5 [720p]", "Breaking Bad", 5, VideoQualityLevel.HD, false)]
   [InlineData("Lost S03 1080p MULTI", "Lost", 3, VideoQualityLevel.FHD, true)]
   public void ParseSeriesMediaTitle_ShouldParseFrenchAndEnglishSeasons(string rawTitle, string expectedTitle, int expectedSeason, VideoQualityLevel expectedQuality, bool expectedMulti) {
      var result = _parser.ParseMediaTitle(rawTitle, MediaType.Series);

      Assert.Equal(expectedTitle, result.Title);
      Assert.Equal(expectedSeason, result.Season);
      Assert.Equal(expectedQuality, result.Quality);
      Assert.Equal(expectedMulti, result.IsMulti);
   }

   [Theory]
   [InlineData("Meurtres.a.Are.S02.AD.MULTi.VFF.1080p.WEB.EAC3.5.1.x264-FRQC", "Meurtres a Are", 2, true, VideoQualityLevel.FHD, VideoCodec.H264, true)]
   [InlineData("Lost S03 1080p MULTI", "Lost", 3, false, VideoQualityLevel.FHD, VideoCodec.Unknown, true)]
   public void ParseSeriesMediaTitle_ShouldDetectAudioDescription(
      string rawTitle,
      string expectedTitle,
      int expectedSeason,
      bool expectedAd,
      VideoQualityLevel expectedQuality,
      VideoCodec expectedCodec,
      bool expectedMulti) {
      var result = _parser.ParseMediaTitle(rawTitle, MediaType.Series);

      Assert.Equal(expectedTitle, result.Title);
      Assert.Equal(expectedSeason, result.Season);
      Assert.Equal(expectedAd, result.HasAudioDescription);
      Assert.Equal(expectedQuality, result.Quality);
      Assert.Equal(expectedCodec, result.Codec);
      Assert.Equal(expectedMulti, result.IsMulti);
   }
}
