namespace MediaSphereWS.Models;

/// <summary>
/// Paramètres d'organisation automatique des dossiers et de renommage des fichiers téléchargés.
/// Compatible avec les conventions Jellyfin / Plex / Emby.
/// </summary>
public class MediaOrganizationSettings {
   public bool OrganizeSeriesFolders { get; set; } = true;
   public bool RenameEpisodes { get; set; } = true;
   public bool RenameMovies { get; set; } = false;
   public bool IncludeQualityTags { get; set; } = true;
}
