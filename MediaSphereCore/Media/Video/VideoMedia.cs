using MediaSphereCore.Enums;

namespace MediaSphereCore.Media.Video; 
public abstract class VideoMedia : MediaBase {
   /// <summary>
   /// Langues audio présentes (peut être Multi).
   /// </summary>
   public List<AudioLanguage> AudioLanguages { get; set; } = [];
   /// <summary>
   /// Langues de sous-titres (utile surtout pour animés).
   /// </summary>
   public List<SubtitleLanguage> Subtitles { get; set; } = [];

   /// <summary>
   /// Qualité vidéo.
   /// </summary>
   public VideoQualityLevel Quality { get; set; } = VideoQualityLevel.Unknown;
   /// <summary>
   /// Codec utilisé pour encoder la vidéo
   /// </summary>
   public VideoCodec Codec { get; set; } = VideoCodec.Unknown;

   /// <summary>
   /// Type ou source de release (WebDl, WebRip, BluRay, Light, Unknown)
   /// </summary>
   public VideoReleaseType ReleaseType { get; set; } = VideoReleaseType.Unknown;

   /// <summary>
   /// Indique si la release est Multi (plus d’une langue audio).
   /// </summary>
   public bool IsMulti => AudioLanguages.Count > 1;

   /// <summary>
   /// Indique si la release contient une piste d'audiodescription (AD).
   /// </summary>
   public bool HasAudioDescription { get; set; }
}
