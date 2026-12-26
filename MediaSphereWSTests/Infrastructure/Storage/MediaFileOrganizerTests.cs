using MediaSphereCore.Enums;
using MediaSphereCore.Media.Video;
using MediaSphereWS.Infrastructure.Storage;
using MediaSphereWS.Models;

namespace MediaSphereWS.Tests.Infrastructure.Storage;

public class MediaFileOrganizerTests {
   [Fact]
   public void ResolveDirectory_EpisodeWithOrganizeEnabled_ShouldCreateShowAndSeasonFolder() {
      var episode = new EpisodeMedia {
         Title = "Severance",
         ParentType = MediaType.Series,
         SeasonNumber = 1,
         EpisodeNumber = 3
      };
      var settings = new MediaOrganizationSettings { OrganizeSeriesFolders = true };

      string result = MediaFileOrganizer.ResolveDirectory("/mnt/medias/Series", episode, settings);

      Assert.Equal(Path.Combine("/mnt/medias/Series", "Severance", "Season 01"), result);
   }

   [Fact]
   public void ResolveDirectory_AnimeEpisodeWithOrganizeEnabled_ShouldCreateShowAndSeasonFolder() {
      var episode = new EpisodeMedia {
         Title = "Frieren: Beyond Journey's End",
         ParentType = MediaType.Anime,
         SeasonNumber = 2,
         EpisodeNumber = 5
      };
      var settings = new MediaOrganizationSettings { OrganizeSeriesFolders = true };

      string result = MediaFileOrganizer.ResolveDirectory("/mnt/medias/Anime", episode, settings);

      Assert.Equal(Path.Combine("/mnt/medias/Anime", "Frieren - Beyond Journey's End", "Season 02"), result);
   }

   [Fact]
   public void ResolveFileName_EpisodeWithQualityTags_ShouldFormatJellyfinNameAndKeepExtension() {
      var episode = new EpisodeMedia {
         Title = "Severance",
         ParentType = MediaType.Series,
         SeasonNumber = 1,
         EpisodeNumber = 3,
         Quality = VideoQualityLevel.FHD,
         ReleaseType = VideoReleaseType.WebDl,
         Codec = VideoCodec.H265,
         AudioLanguages = [AudioLanguage.VF, AudioLanguage.VO]
      };
      var settings = new MediaOrganizationSettings {
         RenameEpisodes = true,
         IncludeQualityTags = true
      };

      string result = MediaFileOrganizer.ResolveFileName("Severance.S01E03.1080p.WEB-DL-GRP.mkv", episode, settings);

      Assert.Equal("Severance - S01E03 [1080p WebDl H265 MULTi].mkv", result);
   }

   [Fact]
   public void ResolveFileName_SingleLanguageEpisode_ShouldIncludeLanguageOrVostfrTag() {
      var vostfr = new EpisodeMedia {
         Title = "Frieren",
         ParentType = MediaType.Anime,
         SeasonNumber = 1,
         EpisodeNumber = 4,
         Quality = VideoQualityLevel.FHD,
         Codec = VideoCodec.H264,
         AudioLanguages = [AudioLanguage.VO],
         Subtitles = [SubtitleLanguage.French]
      };
      var vf = new EpisodeMedia {
         Title = "Severance",
         ParentType = MediaType.Series,
         SeasonNumber = 1,
         EpisodeNumber = 2,
         Quality = VideoQualityLevel.HD,
         ReleaseType = VideoReleaseType.Rip,
         AudioLanguages = [AudioLanguage.VF]
      };
      var settings = new MediaOrganizationSettings {
         RenameEpisodes = true,
         IncludeQualityTags = true
      };

      Assert.Equal(
         "Frieren - S01E04 [1080p H264 VOSTFR].mkv",
         MediaFileOrganizer.ResolveFileName("Frieren.S01E04.VOSTFR.1080p.mkv", vostfr, settings));
      Assert.Equal(
         "Severance - S01E02 [720p Rip VF].mkv",
         MediaFileOrganizer.ResolveFileName("Severance.S01E02.FRENCH.720p.mkv", vf, settings));
   }

   [Fact]
   public void ResolveFileName_EpisodeZero_ShouldRenameAsE00() {
      var episode = new EpisodeMedia {
         Title = "Severance",
         ParentType = MediaType.Series,
         SeasonNumber = 1,
         EpisodeNumber = 0
      };
      var settings = new MediaOrganizationSettings {
         RenameEpisodes = true,
         IncludeQualityTags = false
      };

      Assert.Equal(
         "Severance - S01E00.mkv",
         MediaFileOrganizer.ResolveFileName("Severance.S01E00.1080p.mkv", episode, settings));
   }

   [Fact]
   public void ResolveFileName_FullSeasonPack_ShouldKeepOriginalServerFileName() {
      var pack = new EpisodeMedia {
         Title = "Severance",
         ParentType = MediaType.Series,
         SeasonNumber = 1,
         EpisodeNumber = null
      };
      var settings = new MediaOrganizationSettings { RenameEpisodes = true };

      const string serverFile = "Severance.S01.COMPLETE.1080p.mkv";
      Assert.Equal(serverFile, MediaFileOrganizer.ResolveFileName(serverFile, pack, settings));
   }

   [Fact]
   public void ResolveMovie_RenameWithAndWithoutTags_ShouldNotCreateSubfolder() {
      var movie = new MovieMedia {
         Title = "Dune: Part Two",
         Year = 2024,
         Quality = VideoQualityLevel.UHD,
         ReleaseType = VideoReleaseType.BluRay,
         Codec = VideoCodec.H265
      };

      var withTags = new MediaOrganizationSettings {
         RenameMovies = true,
         IncludeQualityTags = true
      };
      Assert.Equal("/mnt/medias/Movies", MediaFileOrganizer.ResolveDirectory("/mnt/medias/Movies", movie, withTags));
      Assert.Equal(
         "Dune - Part Two (2024) [2160p BluRay H265].mkv",
         MediaFileOrganizer.ResolveFileName("Dune.Part.Two.2024.2160p.BluRay.x265.mkv", movie, withTags));

      var withoutTags = new MediaOrganizationSettings {
         RenameMovies = true,
         IncludeQualityTags = false
      };
      Assert.Equal("/mnt/medias/Movies", MediaFileOrganizer.ResolveDirectory("/mnt/medias/Movies", movie, withoutTags));
      Assert.Equal(
         "Dune - Part Two (2024).mkv",
         MediaFileOrganizer.ResolveFileName("Dune.Part.Two.2024.2160p.BluRay.x265.mkv", movie, withoutTags));
   }

   [Fact]
   public void ResolveFileName_WhenDisabled_ShouldKeepOriginalServerFileName() {
      var episode = new EpisodeMedia { Title = "Dark", SeasonNumber = 1, EpisodeNumber = 1 };
      var movie = new MovieMedia { Title = "Matrix", Year = 1999 };
      var disabled = new MediaOrganizationSettings {
         OrganizeSeriesFolders = false,
         RenameEpisodes = false,
         RenameMovies = false
      };

      Assert.Equal("/Series", MediaFileOrganizer.ResolveDirectory("/Series", episode, disabled));
      Assert.Equal("raw_ep.mp4", MediaFileOrganizer.ResolveFileName("raw_ep.mp4", episode, disabled));
      Assert.Equal("/Movies", MediaFileOrganizer.ResolveDirectory("/Movies", movie, disabled));
      Assert.Equal("raw_movie.mkv", MediaFileOrganizer.ResolveFileName("raw_movie.mkv", movie, disabled));
   }

   [Fact]
   public void SanitizeName_IllegalCharacters_ShouldProduceSafeName() {
      string result = MediaFileOrganizer.SanitizeName("What? A/Bad: Name* \"Here\" | Test...");

      Assert.Equal("What A Bad - Name Here Test", result);
   }
}
