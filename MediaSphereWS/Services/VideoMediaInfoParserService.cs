using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;
using System.Text.RegularExpressions;

namespace MediaSphereWS.Services;

public class VideoMediaInfoParserService : IVideoMediaInfoParserService {
   public VideoMediaInfo ParseMediaTitle(string title) {
      VideoMediaInfo mediaInfo = new VideoMediaInfo {
         Quality = VideoQualityLevel.Unknown,
         AudioLanguages = [],
         Subtitles = [],
         IsMulti = false
      };

      // Normalize title for easier parsing
      string normalizedTitle = title.ToUpperInvariant();

      // --- Parse Quality ---
      if (Regex.IsMatch(normalizedTitle, @"\b4K\b|\b2160P\b")) {
         mediaInfo.Quality = VideoQualityLevel.UHD_4K;
      } else if (Regex.IsMatch(normalizedTitle, @"\b1080P\b")) {
         mediaInfo.Quality = VideoQualityLevel.HD_1080p;
      } else if (Regex.IsMatch(normalizedTitle, @"\b720P\b")) {
         mediaInfo.Quality = VideoQualityLevel.HD_720p;
      } else if (Regex.IsMatch(normalizedTitle, @"\bSD\b")) {
         mediaInfo.Quality = VideoQualityLevel.SD;
      }

      // --- Parse Audio Languages ---
      // Prioritize TrueFrench/French
      if (Regex.IsMatch(normalizedTitle, @"\bTRUEFRENCH\b|\bFRENCH\b")) {
         mediaInfo.AudioLanguages.Add(AudioLanguage.VFF); // Assuming VFF for TrueFrench/French
      }
      if (Regex.IsMatch(normalizedTitle, @"\bVOSTFR\b")) {
         if (!mediaInfo.AudioLanguages.Contains(AudioLanguage.VO))
            mediaInfo.AudioLanguages.Add(AudioLanguage.VO);
         if (!mediaInfo.Subtitles.Contains(SubtitleLanguage.French))
            mediaInfo.Subtitles.Add(SubtitleLanguage.French);
      } else if (Regex.IsMatch(normalizedTitle, @"\bVO\b")) // Check VO only if not VOSTFR
        {
         if (!mediaInfo.AudioLanguages.Contains(AudioLanguage.VO))
            mediaInfo.AudioLanguages.Add(AudioLanguage.VO);
      }

      if (Regex.IsMatch(normalizedTitle, @"\bMULTI\b")) {
         mediaInfo.IsMulti = true;
         // If "MULTI" is present, we assume it has multiple audio tracks.
         // We might add AudioLanguage.VQF as a generic 'multi-language' indicator if it exists and makes sense.
         // For now, if explicit languages aren't found, but MULTI is, we'll rely on IsMulti flag.
         if (mediaInfo.AudioLanguages.Count == 0 && Regex.IsMatch(normalizedTitle, @"\bVFF\b")) // check for specific VFF for multi releases
         {
            mediaInfo.AudioLanguages.Add(AudioLanguage.VFF);
         }
         if (mediaInfo.AudioLanguages.Count == 0 && Regex.IsMatch(normalizedTitle, @"\bVO\b")) // check for specific VO for multi releases
         {
            mediaInfo.AudioLanguages.Add(AudioLanguage.VO);
         }
      } else if (mediaInfo.AudioLanguages.Count == 0) // If no explicit language found and not multi, assume VO by default if nothing else implies french
        {
         mediaInfo.AudioLanguages.Add(AudioLanguage.VO);
      }


      // --- Parse Subtitles (beyond VOSTFR) ---
      if ((Regex.IsMatch(normalizedTitle, @"\bSUBFRENCH\b|\bSTFR\b") || (Regex.IsMatch(normalizedTitle, @"\bSUB\b") && Regex.IsMatch(normalizedTitle, @"\bFR\b")))
          && !mediaInfo.Subtitles.Contains(SubtitleLanguage.French)) {
         mediaInfo.Subtitles.Add(SubtitleLanguage.French);
      }
      if (Regex.IsMatch(normalizedTitle, @"\bSUBENG\b|\bSTEN\b|\bENGSUB\b") && !mediaInfo.Subtitles.Contains(SubtitleLanguage.English)) {
         mediaInfo.Subtitles.Add(SubtitleLanguage.English);
      }


      // --- Parse Year ---
      Match yearMatch = Regex.Match(normalizedTitle, @"\b(19|20)\d{2}\b");
      if (yearMatch.Success) {
         if (int.TryParse(yearMatch.Value, out int year)) {
            mediaInfo.Year = year;
         }
      }

      // --- Parse Season and Episode ---
      // SxxExx pattern (e.g., S01E05)
      Match seasonEpisodeMatch = Regex.Match(normalizedTitle, @"\bS(\d{1,2})E(\d{1,3})\b");
      if (seasonEpisodeMatch.Success) {
         if (int.TryParse(seasonEpisodeMatch.Groups[1].Value, out int season)) {
            mediaInfo.Season = season;
         }
         if (int.TryParse(seasonEpisodeMatch.Groups[2].Value, out int episode)) {
            mediaInfo.Episode = episode;
         }
      } else {
         // Try 01x05 pattern
         Match altSeasonEpisodeMatch = Regex.Match(normalizedTitle, @"\b(\d{1,2})X(\d{1,3})\b");
         if (altSeasonEpisodeMatch.Success) {
            if (int.TryParse(altSeasonEpisodeMatch.Groups[1].Value, out int season)) {
               mediaInfo.Season = season;
            }
            if (int.TryParse(altSeasonEpisodeMatch.Groups[2].Value, out int episode)) {
               mediaInfo.Episode = episode;
            }
         }
      }

      return mediaInfo;
   }
}
