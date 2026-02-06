using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;
using System.Text.RegularExpressions;
using MediaSphereCore.Enums;

namespace MediaSphereWS.Services;

[RegisterTransient]

public partial class VideoMediaInfoParserService : IVideoMediaInfoParserService {
   // Regex for quality
   [GeneratedRegex(@"\b(4K|2160P?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex Quality4KRegex();
   [GeneratedRegex(@"\b(FHD|1080P?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex Quality1080pRegex();
   [GeneratedRegex(@"\b(HD|720P|HDRIP?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex Quality720pRegex();
   [GeneratedRegex(@"\b(WEBRIP|DVDRIP|BDRIP)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex QualitySDRegex();

   // Regex for codec
   [GeneratedRegex(@"\b(h264|x264|h 264|x 264)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex H264CodecRegex();
   [GeneratedRegex(@"\b(h265|x265|h 265|x 265|HVEC)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex H265CodecRegex();
   [GeneratedRegex(@"\bAV1\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex AV1CodecRegex();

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

   // Regex for season and episode
   [GeneratedRegex(@"\bS(\d{1,2})E(\d{1,3})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex SeasonEpisodeSxxExxRegex();
   [GeneratedRegex(@"\b(\d{1,2})X(\d{1,3})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex SeasonEpisodeAltRegex();

   [GeneratedRegex(@"\b(Slay3R|TyHD|Tsundere-Raws)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex SpecificReleaseGroupRegex();



   [GeneratedRegex(@"\s*(\(|\[)[^)]*(\)|\])\s*$", RegexOptions.Compiled)]
   private static partial Regex TrailingParenthesesBracketsRegex();

   [GeneratedRegex(@"[._-]", RegexOptions.Compiled)]
   private static partial Regex SeparatorToSpaceRegex();

   [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
   private static partial Regex MultipleSpacesRegex();

   [GeneratedRegex(@"\b(Season|S\d{1,2})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex SeasonWordRegex();

   [GeneratedRegex(@"\b(Episode|Part)\s*\d+\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex EpisodePartWordRegex();

   [GeneratedRegex(@"\s+\d+$", RegexOptions.Compiled)]
   private static partial Regex TrailingNumbersRegex();

   [GeneratedRegex(@"\b(WEB-DL|WEBRIP|WEB|HDR|SDR|5\.1|7\.1|DV|BDRIP|BLURAY|BRRIP|HDDVD|DVD|DVDRIP|XVID|DIVX|H264|H265|X264|X265|HEVC|AAC|AC3|DTS|EAC3|FLAC|MP3|XVID|REMUX|DUBBED|SUBBED|PROPER|REPACK|RERIP|UNRATED|EXTENDED|DIRECTORS CUT|CR|FANSUB|FW)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex GenericVideoTagsRegex();

   [GeneratedRegex(@"\b(mkv|mp4|avi|srt)$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   private static partial Regex FileExtensionRegex();

   [GeneratedRegex(@"\s*[-_. ]\s*", RegexOptions.Compiled)]
   private static partial Regex LeftoverDelimitersRegex();

   [GeneratedRegex(@"\s*[\[\(]\s*$", RegexOptions.Compiled)]
   private static partial Regex TrailingOpeningBracketRegex();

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

         // --- Parse Audio Languages ---
         bool isTrueFrench = TrueFrenchRegex().IsMatch(normalizedTitle);
      bool isVFQ = VFQRegex().IsMatch(normalizedTitle);
      bool isVF = VFRegex().IsMatch(normalizedTitle);
      bool isVostfr = VostfrRegex().IsMatch(normalizedTitle);
      bool isVo = VoRegex().IsMatch(normalizedTitle);
      bool isMulti = MultiRegex().IsMatch(normalizedTitle);

      if (isTrueFrench) {
         mediaInfo.AudioLanguages.Add(AudioLanguage.VFF);
      }

      if (isVFQ) { 
         mediaInfo.AudioLanguages.Add(AudioLanguage.VQF);
      }

      if (isVF) {
         mediaInfo.AudioLanguages.Add(AudioLanguage.VF);
      }

      if (isVostfr) {
         if (!mediaInfo.AudioLanguages.Contains(AudioLanguage.VO))
            mediaInfo.AudioLanguages.Add(AudioLanguage.VO);
         if (!mediaInfo.Subtitles.Contains(SubtitleLanguage.French))
            mediaInfo.Subtitles.Add(SubtitleLanguage.French);
      }

      if (isVo) {
         mediaInfo.AudioLanguages.Add(AudioLanguage.VO);
      }

      if (isMulti) {
         mediaInfo.IsMulti = true;
         if (!mediaInfo.AudioLanguages.Contains(AudioLanguage.VO))
            mediaInfo.AudioLanguages.Add(AudioLanguage.VO);
         if (!isVF && !isVFQ && !isTrueFrench) { // Si aucune langue n'est présente alors on dit que c'est VF  (on sait pas quelle vf)
            mediaInfo.AudioLanguages.Add(AudioLanguage.VF);
         }
         if (!mediaInfo.Subtitles.Contains(SubtitleLanguage.French))
            mediaInfo.Subtitles.Add(SubtitleLanguage.French);
         if (!mediaInfo.Subtitles.Contains(SubtitleLanguage.English))
            mediaInfo.Subtitles.Add(SubtitleLanguage.English);
      }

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
         Match seasonEpisodeMatch = SeasonEpisodeSxxExxRegex().Match(normalizedTitle);
         if (seasonEpisodeMatch.Success) {
            if (int.TryParse(seasonEpisodeMatch.Groups[1].Value, out int season)) {
               mediaInfo.Season = season;
            }
            if (int.TryParse(seasonEpisodeMatch.Groups[2].Value, out int episode)) {
               mediaInfo.Episode = episode;
            }
         } else {
            Match altSeasonEpisodeMatch = SeasonEpisodeAltRegex().Match(normalizedTitle);
            if (altSeasonEpisodeMatch.Success) {
               if (int.TryParse(altSeasonEpisodeMatch.Groups[1].Value, out int season)) {
                  mediaInfo.Season = season;
               }
               if (int.TryParse(altSeasonEpisodeMatch.Groups[2].Value, out int episode)) {
                  mediaInfo.Episode = episode;
               }
            }
         }
      }

      // --- Extract Title based on user's advice ---
      // The title starts at the beginning and ends when the first metadata tag is found.
      int titleEndIndex = title.Length;
      string tempRawTitle = title; 

      // Regexes that mark the end of the title. Order matters.
      List<Regex> titleEndingRegexes = [
         SeasonEpisodeSxxExxRegex(),
         SeasonEpisodeAltRegex(),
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
         SubFrenchRegex(),
         SubEngRegex(),
         SubtitleTagRegex(),
         GenericVideoTagsRegex(),
         SpecificReleaseGroupRegex(), 
         // ReleaseGroupPatternRegex() is excluded because it's too aggressive and matches title words
         FileExtensionRegex()
      ];

      foreach (Regex regex in titleEndingRegexes) {
         Match match = regex.Match(tempRawTitle);
         if (match.Success && match.Index > 0 && match.Index < titleEndIndex) {
            titleEndIndex = match.Index;
         }
      }

      // Smart backtrack: if the cut point is preceded by an opening bracket/parenthesis (possibly with spaces),
      // cut *before* that bracket instead.
      // Example: "Title [Tag]" -> Tag found at index X. We want to cut before '['.
      
      // Look backwards from titleEndIndex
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
      extractedTitle = LeftoverDelimitersRegex().Replace(extractedTitle, " "); 
      extractedTitle = MultipleSpacesRegex().Replace(extractedTitle, " ");

      mediaInfo.Title = extractedTitle.Trim();

      return mediaInfo;
   }
}
