using System.Text.RegularExpressions;
using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereWS.Models;

namespace MediaSphereWS.Infrastructure.Storage;

/// <summary>
/// Construit les chemins de destination et noms de fichiers organisés (conventions Jellyfin / Plex).
/// Les métadonnées de qualité sont placées entre crochets [...] afin d'être ignorées par Jellyfin/Plex
/// tout en restant lisibles lors d'un futur scan sans base de données.
/// </summary>
public static partial class MediaFileOrganizer {
   private static readonly HashSet<char> InvalidChars =
   [
      .. Path.GetInvalidFileNameChars(),
      '<', '>', ':', '"', '/', '\\', '|', '?', '*'
   ];

   public static string ResolveDirectory(string baseDirectory, MediaBase? media, MediaOrganizationSettings settings) {
      if (media is null) return baseDirectory;

      if (media is EpisodeMedia episode && settings.OrganizeSeriesFolders) {
         string showFolder = SanitizeName(episode.Title);
         if (string.IsNullOrWhiteSpace(showFolder)) return baseDirectory;

         string seasonFolder = FormatSeasonFolder(episode.SeasonNumber);
         return Path.Combine(baseDirectory, showFolder, seasonFolder);
      }

      return baseDirectory;
   }

   public static string? ResolveFileNameBase(MediaBase? media, MediaOrganizationSettings settings) {
      if (media is null) return null;

      if (media is EpisodeMedia episode && settings.RenameEpisodes && episode.EpisodeNumber is >= 0) {
         string showTitle = SanitizeName(episode.Title);
         if (string.IsNullOrWhiteSpace(showTitle)) return null;

         string seasonEpisode = $"S{Math.Max(0, episode.SeasonNumber):D2}E{episode.EpisodeNumber.Value:D2}";
         string tags = settings.IncludeQualityTags ? FormatVideoTagsSuffix(episode) : string.Empty;
         return $"{showTitle} - {seasonEpisode}{tags}";
      }

      if (media is MovieMedia movie && settings.RenameMovies) {
         string movieBaseName = FormatMovieBaseName(movie);
         if (string.IsNullOrWhiteSpace(movieBaseName)) return null;

         string tags = settings.IncludeQualityTags ? FormatVideoTagsSuffix(movie) : string.Empty;
         return $"{movieBaseName}{tags}";
      }

      return null;
   }

   public static string ResolveFileName(string serverFileName, MediaBase? media, MediaOrganizationSettings settings) {
      string? baseName = ResolveFileNameBase(media, settings);
      return baseName is null
         ? serverFileName
         : $"{baseName}{Path.GetExtension(serverFileName)}";
   }

   public static string FormatSeasonFolder(int seasonNumber) =>
      $"Season {Math.Max(0, seasonNumber):D2}";

   public static string FormatMovieBaseName(MovieMedia movie) {
      string title = SanitizeName(movie.Title);
      if (string.IsNullOrWhiteSpace(title)) return string.Empty;

      return movie.Year is > 0 ? $"{title} ({movie.Year})" : title;
   }

   public static string FormatVideoTagsSuffix(VideoMedia video) {
      List<string> tags = [];

      string? quality = video.Quality switch {
         VideoQualityLevel.SD => "480p",
         VideoQualityLevel.HD => "720p",
         VideoQualityLevel.FHD => "1080p",
         VideoQualityLevel.UHD => "2160p",
         _ => null
      };
      if (quality is not null) tags.Add(quality);

      if (video.ReleaseType != VideoReleaseType.Unknown) {
         tags.Add(video.ReleaseType.ToString());
      }

      if (video.Codec != VideoCodec.Unknown) {
         tags.Add(video.Codec.ToString());
      }

      if (video.IsMulti) {
         tags.Add("MULTi");
      } else {
         AudioLanguage singleAudio = video.AudioLanguages.FirstOrDefault(a => a != AudioLanguage.Unknown);
         if (singleAudio == AudioLanguage.VO && video.Subtitles.Contains(SubtitleLanguage.French)) {
            tags.Add("VOSTFR");
         } else if (singleAudio != AudioLanguage.Unknown) {
            tags.Add(singleAudio.ToString());
         }
      }

      return tags.Count > 0 ? $" [{string.Join(' ', tags)}]" : string.Empty;
   }

   public static string SanitizeName(string? name) {
      if (string.IsNullOrWhiteSpace(name)) return string.Empty;

      string normalized = name
         .Replace(": ", " - ")
         .Replace(":", " - ")
         .Replace('/', ' ')
         .Replace('\\', ' ');
      string filtered = new([.. normalized.Where(c => !InvalidChars.Contains(c))]);
      string cleaned = MultiSpaceRegex().Replace(filtered, " ");
      return cleaned.Trim(' ', '.');
   }

   [GeneratedRegex(@"\s{2,}")]
   private static partial Regex MultiSpaceRegex();
}
