using MediaSphereCore.Enums;
using System.Text.Json.Serialization;

namespace MediaSphereCore.Media.Video;

/// <summary>
/// Représente un anime complet (avec saisons/épisodes).
/// Hérite de SeriesMedia et permet de cibler le dossier de sortie Anime.
/// </summary>
public class AnimeMedia : SeriesMedia {
   [JsonIgnore]
   public override MediaType Type => MediaType.Anime;
}
