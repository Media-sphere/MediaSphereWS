using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;
using System.Text.RegularExpressions;
using MediaSphereCore.Enums;

namespace MediaSphereWS.Services;

[RegisterTransient]

public partial class VideoMediaInfoParserService : IVideoMediaInfoParserService {
   // Regex for quality
   [GeneratedRegex(@"\b(4K|2160P?|ULTRA HD)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex Quality4KRegex();
   [GeneratedRegex(@"\b(FHD|1080P?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex Quality1080pRegex();
   [GeneratedRegex(@"\b(HDTV|HD|720P?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex Quality720pRegex();
   [GeneratedRegex(@"\b(WEBRIP|DVDRIP|BDRIP|BRRIP)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex QualitySDRegex();

   // Regex for codec
   [GeneratedRegex(@"\b(h264|x264|h 264|x 264)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex H264CodecRegex();
   [GeneratedRegex(@"\b(h265|x265|h 265|x 265|HEVC)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex H265CodecRegex();
   [GeneratedRegex(@"\bAV1\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex AV1CodecRegex();

   // Regex for release types
   [GeneratedRegex(@"\b(HDLIGHT|4KLIGHT|LIGHT|4K LIGHT|HD LIGHT)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex ReleaseLightRegex();
   [GeneratedRegex(@"\b(REMUX|BLURAY|BLU-RAY)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex ReleaseBluRayRegex();
   [GeneratedRegex(@"\b(WEB-DL|WEBDL|WEB\.DL)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex ReleaseWebDlRegex();
   [GeneratedRegex(@"\b(WEBRIP|WEB-RIP|BDRIP|BRRIP)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex ReleaseRipRegex();

   // Regex for audio languages
   [GeneratedRegex(@"\b(TRUEFRENCH|VFF|VF2)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex TrueFrenchRegex();
   [GeneratedRegex(@"\b(FRENCH|VF)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex VFRegex();
   [GeneratedRegex(@"\b(VFQ)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex VFQRegex();
   [GeneratedRegex(@"\bVOSTFR\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex VostfrRegex();
   [GeneratedRegex(@"\bVO\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex VoRegex();
   [GeneratedRegex(@"\bMULTI\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex MultiRegex();

   // Regex for subtitles
   [GeneratedRegex(@"\b(SUBFRENCH|STFR)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex SubFrenchRegex();
   [GeneratedRegex(@"\b(SUBENG|STEN|ENGSUB)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex SubEngRegex();
   [GeneratedRegex(@"\b(SUB|ST|SUBS)\b(?!FR|EN)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex SubtitleTagRegex();

   // Regex for year
   [GeneratedRegex(@"\b(19|20)\d{2}\b", RegexOptions.Compiled)]
   private static partial Regex YearRegex();

   // Unified regex for season and episode (supports S01E04, 02x04, 03x05, s03x05, EP1180, Episode 1180, etc.)
   [GeneratedRegex(@"(?:\bS?(\d{1,2})[EX]|\b(?:EPISODE|EP)\s*[-._ ]?|\bE(?=\d))(\d{1,4})V?(\d)?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex SeasonEpisodeRegex();

   [GeneratedRegex(@"\b(?:Season|Saison|S)\s*(\d{1,2})\b|\b(?:Season|Saison)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex SeasonWordRegex();

   [GeneratedRegex(@"\b(Episode|Part)\s*\d+\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex EpisodePartWordRegex();

   [GeneratedRegex(@"\bAD\b", RegexOptions.Compiled)]
   private static partial Regex AudioDescriptionRegex();

   [GeneratedRegex(@"\b(Slay3R|TyHD|Tsundere[-_ ]?Raws)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex SpecificReleaseGroupRegex();

   [GeneratedRegex(@"[._-]", RegexOptions.Compiled)]
   private static partial Regex SeparatorToSpaceRegex();

   [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
   private static partial Regex MultipleSpacesRegex();

   [GeneratedRegex(@"\b(WEB-DL|WEBRIP|WEB|HDR|SDR|5\.1|7\.1|DV|BDRIP|BLURAY|BLU-RAY|BRRIP|HDLIGHT|HDRIP|HDDVD|DVD|DVDRIP|XVID|DIVX|H264|H265|X264|X265|HEVC|AAC|AC3|DTS|EAC3|FLAC|MP3|REMUX|DUBBED|SUBBED|PROPER|REPACK|RERIP|UNRATED|EXTENDED|DIRECTORS CUT|CR|FANSUB|FW)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex GenericVideoTagsRegex();

   [GeneratedRegex(@"\b(mkv|mp4|avi|srt)$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex FileExtensionRegex();

   private static readonly Regex[] TitleEndingRegexes = [
      SeasonEpisodeRegex(),
      SeasonWordRegex(),
      EpisodePartWordRegex(),
      YearRegex(),
      Quality4KRegex(),
      Quality1080pRegex(),
      Quality720pRegex(),
      QualitySDRegex(),
      H264CodecRegex(),
      H265CodecRegex(),
      AV1CodecRegex(),
      TrueFrenchRegex(),
      VFQRegex(),
      VostfrRegex(),
      VoRegex(),
      MultiRegex(),
      AudioDescriptionRegex(),
      SubFrenchRegex(),
      SubEngRegex(),
      SubtitleTagRegex(),
      GenericVideoTagsRegex(),
      SpecificReleaseGroupRegex(),
      FileExtensionRegex()
   ];

   public VideoMediaInfo ParseMediaTitle(string title, MediaType mediaType) {
      // Default value as per updated struct
      VideoMediaInfo mediaInfo = new VideoMediaInfo {
         Title = string.Empty,
         Quality = VideoQualityLevel.Unknown,
         AudioLanguages = [],
         Subtitles = [],
         IsMulti = false
      };

      // Normalize title for easier parsing
      string normalizedTitle = title.Replace('.', ' ').Trim().ToUpperInvariant();


      // --- Parse Quality ---
      if (Quality4KRegex().IsMatch(normalizedTitle)) {
         mediaInfo.Quality = VideoQualityLevel.UHD;
      } else if (Quality1080pRegex().IsMatch(normalizedTitle)) {
         mediaInfo.Quality = VideoQualityLevel.FHD;
      } else if (Quality720pRegex().IsMatch(normalizedTitle)) {
         mediaInfo.Quality = VideoQualityLevel.HD;
      } else if (QualitySDRegex().IsMatch(normalizedTitle)) {
         mediaInfo.Quality = VideoQualityLevel.SD;
      }

      // --- Parse Codec ---
      if (H264CodecRegex().IsMatch(normalizedTitle)) {
         mediaInfo.Codec = VideoCodec.H264;
      } else if (H265CodecRegex().IsMatch(normalizedTitle)) {
         mediaInfo.Codec = VideoCodec.H265;
      } else if (AV1CodecRegex().IsMatch(normalizedTitle)){
         mediaInfo.Codec = VideoCodec.AV1;
      } else {
         mediaInfo.Codec = VideoCodec.Unknown;
      }

      // --- Parse Release Type ---
      if (ReleaseLightRegex().IsMatch(normalizedTitle)) {
         mediaInfo.ReleaseType = VideoReleaseType.Light;
      } else if (ReleaseBluRayRegex().IsMatch(normalizedTitle)) {
         mediaInfo.ReleaseType = VideoReleaseType.BluRay;
      } else if (ReleaseWebDlRegex().IsMatch(normalizedTitle)) {
         mediaInfo.ReleaseType = VideoReleaseType.WebDl;
      } else if (ReleaseRipRegex().IsMatch(normalizedTitle)) {
         mediaInfo.ReleaseType = VideoReleaseType.Rip;
      } else {
         mediaInfo.ReleaseType = VideoReleaseType.Unknown;
      }

      // --- Parse Audio Languages ---
      bool isTrueFrench = TrueFrenchRegex().IsMatch(normalizedTitle);
      bool isVFQ = VFQRegex().IsMatch(normalizedTitle);
      bool isVF = VFRegex().IsMatch(normalizedTitle);
      bool isVostfr = VostfrRegex().IsMatch(normalizedTitle);
      bool isVo = VoRegex().IsMatch(normalizedTitle);
      bool isMulti = MultiRegex().IsMatch(normalizedTitle);

      if (isTrueFrench && !mediaInfo.AudioLanguages.Contains(AudioLanguage.VFF)) {
         mediaInfo.AudioLanguages.Add(AudioLanguage.VFF);
      }

      if (isVFQ && !mediaInfo.AudioLanguages.Contains(AudioLanguage.VQF)) { 
         mediaInfo.AudioLanguages.Add(AudioLanguage.VQF);
      }

      if (isVF && !mediaInfo.AudioLanguages.Contains(AudioLanguage.VF)) {
         mediaInfo.AudioLanguages.Add(AudioLanguage.VF);
      }

      if (isVostfr) {
         if (!mediaInfo.AudioLanguages.Contains(AudioLanguage.VO))
            mediaInfo.AudioLanguages.Add(AudioLanguage.VO);
         if (!mediaInfo.Subtitles.Contains(SubtitleLanguage.French))
            mediaInfo.Subtitles.Add(SubtitleLanguage.French);
      }

      if (isVo && !mediaInfo.AudioLanguages.Contains(AudioLanguage.VO)) {
         mediaInfo.AudioLanguages.Add(AudioLanguage.VO);
      }

      if (isMulti) {
         mediaInfo.IsMulti = true;
         if (!mediaInfo.AudioLanguages.Contains(AudioLanguage.VO))
            mediaInfo.AudioLanguages.Add(AudioLanguage.VO);
         if (!isVF && !isVFQ && !isTrueFrench && !mediaInfo.AudioLanguages.Contains(AudioLanguage.VF)) { // Si aucune langue n'est présente alors on dit que c'est VF (on sait pas quelle vf)
            mediaInfo.AudioLanguages.Add(AudioLanguage.VF);
         }
         if (!mediaInfo.Subtitles.Contains(SubtitleLanguage.French))
            mediaInfo.Subtitles.Add(SubtitleLanguage.French);
         if (!mediaInfo.Subtitles.Contains(SubtitleLanguage.English))
            mediaInfo.Subtitles.Add(SubtitleLanguage.English);
      }

      // --- Parse Audio Description ---
      mediaInfo.HasAudioDescription = AudioDescriptionRegex().IsMatch(title.Replace('.', ' '));

      // --- Parse Subtitles (beyond VOSTFR) ---
      if (SubFrenchRegex().IsMatch(normalizedTitle) && !mediaInfo.Subtitles.Contains(SubtitleLanguage.French)) {
         mediaInfo.Subtitles.Add(SubtitleLanguage.French);
      }
      if (SubEngRegex().IsMatch(normalizedTitle) && !mediaInfo.Subtitles.Contains(SubtitleLanguage.English)) {
         mediaInfo.Subtitles.Add(SubtitleLanguage.English);
      }

      // --- Parse Year ---
      Match yearMatch = YearRegex().Match(normalizedTitle);
      if (yearMatch.Success && int.TryParse(yearMatch.Value, out int year)) {
         mediaInfo.Year = year;
      }

      // --- Parse Season and Episode (conditional on mediaType) ---
      if (mediaType == MediaType.Series || mediaType == MediaType.Episode || mediaType == MediaType.Anime) {
         Match seasonEpisodeMatch = SeasonEpisodeRegex().Match(normalizedTitle);
         if (seasonEpisodeMatch.Success) {
            if (seasonEpisodeMatch.Groups[1].Success && int.TryParse(seasonEpisodeMatch.Groups[1].Value, out int season)) {
               mediaInfo.Season = season;
            } else {
               // Season is optional (e.g. anime like One Piece EP1180) -> default to season 1
               mediaInfo.Season = 1;
            }

            if (int.TryParse(seasonEpisodeMatch.Groups[2].Value, out int episode)) {
               mediaInfo.Episode = episode;
            }
         } else {
            Match seasonMatch = SeasonWordRegex().Match(normalizedTitle);
            if (seasonMatch.Success && seasonMatch.Groups[1].Success && int.TryParse(seasonMatch.Groups[1].Value, out int sNum)) {
               mediaInfo.Season = sNum;
            }
         }
      }

      // --- Extract Title based on metadata tags ---
      // The title starts at the beginning and ends when the first metadata tag is found.
      int titleEndIndex = title.Length;
      string tempRawTitle = title; 

      foreach (Regex regex in TitleEndingRegexes) {
         Match match = regex.Match(tempRawTitle);
         if (match.Success && match.Index > 0 && match.Index < titleEndIndex) {
            titleEndIndex = match.Index;
         }
      }

      // Smart backtrack: if the cut point is preceded by an opening bracket/parenthesis (possibly with spaces),
      // cut *before* that bracket instead.
      // Example: "Title [Tag]" -> Tag found at index X. We want to cut before '['.
      int backtrackIndex = titleEndIndex - 1;
      while (backtrackIndex >= 0 && char.IsWhiteSpace(title[backtrackIndex])) {
         backtrackIndex--;
      }

      if (backtrackIndex >= 0) {
         char c = title[backtrackIndex];
         if (c == '[' || c == '(' || c == '{' || c == '-') {
            titleEndIndex = backtrackIndex;
         }
      }

      // Extract the title part
      string extractedTitle = title.Substring(0, titleEndIndex).Trim();

      // Clean up common delimiters and multiple spaces within the extracted title
      extractedTitle = SeparatorToSpaceRegex().Replace(extractedTitle, " ");
      extractedTitle = MultipleSpacesRegex().Replace(extractedTitle, " ");

      mediaInfo.Title = extractedTitle.Trim();

      return mediaInfo;
   }
}
