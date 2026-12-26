using MediaSphereCore.Enums;

namespace MediaSphereWS.Models;

/// <summary>
/// Chemins de téléchargement configurables par type de média.
/// Supporte les chemins relatifs (résolus depuis le dossier de l'application) et absolus (ex: /mnt/nas/Movies).
/// </summary>
public class MediaPathsSettings {
   public string Movies { get; set; } = "./Data/Medias/Movies";
   public string Series { get; set; } = "./Data/Medias/Series";
   public string Anime { get; set; } = "./Data/Medias/Anime";
   public string Books { get; set; } = "./Data/Medias/Books";
   public string Music { get; set; } = "./Data/Medias/Music";
   public string Software { get; set; } = "./Data/Medias/Software";
   public string Videos { get; set; } = "./Data/Medias/Videos";

   public string GetPath(MediaType type) {
      string rawPath = type switch {
         MediaType.Movie => Movies,
         MediaType.Series or MediaType.Episode => Series,
         MediaType.Anime => Anime,
         MediaType.Book => Books,
         MediaType.Music => Music,
         MediaType.Software => Software,
         MediaType.Video => Videos,
         _ => throw new NotSupportedException($"No download path mapping is defined for media type '{type}'.")
      };

      if (string.IsNullOrWhiteSpace(rawPath)) {
         throw new InvalidOperationException($"Download directory for media type '{type}' is not configured. Please set it in Settings.");
      }

      string trimmed = rawPath.Trim();
      return Path.IsPathRooted(trimmed)
         ? trimmed
         : Path.GetFullPath(trimmed, AppContext.BaseDirectory);
   }
}
