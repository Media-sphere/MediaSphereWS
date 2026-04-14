namespace MediaSphereWS.Models;

public class ProbeInfo {
   public string Id { get; set; } = string.Empty;
   public string Name { get; set; } = string.Empty;
   public string Description { get; set; } = string.Empty;
   public string Type { get; set; } = string.Empty; // "Sources" or "Debriders"
   public string LatestVersion { get; set; } = string.Empty;
   public List<ProbeVersion> Versions { get; set; } = [];
   
   // Derived properties for UI
   public string LogoUrl { get; set; } = string.Empty;
   public bool IsInstalled { get; set; }
   public string InstalledVersion { get; set; } = string.Empty;
   public bool IsReady { get; set; }

   // Restart state
   public bool IsRestartPending { get; set; }
   public ProbePendingAction PendingAction { get; set; } = ProbePendingAction.None;

   // Server context for compatibility
   public string ServerVersion { get; set; } = string.Empty;

   public bool IsCompatible {
      get {
         var latestVersionInfo = Versions.FirstOrDefault(v => v.Version == LatestVersion);
         if (latestVersionInfo == null || string.IsNullOrEmpty(ServerVersion)) return true;

         if (Version.TryParse(ServerVersion, out var vServer) && Version.TryParse(latestVersionInfo.MinServerVersion, out var vMin)) {
            return vServer >= vMin;
         }
         return true;
      }
   }

   public bool HasUpdate {
      get {
         if (string.IsNullOrEmpty(InstalledVersion) || string.IsNullOrEmpty(LatestVersion)) return false;

         if (Version.TryParse(InstalledVersion, out var vInstalled) && Version.TryParse(LatestVersion, out var vLatest)) {
            // Normalisation : on compare les versions. vLatest > vInstalled signifie qu'une maj est requise.
            // .NET considère que 1.0.0.0 est supérieur à 1.0.0 (car révision 0 > -1), 
            // on va donc forcer la comparaison sur les composants présents.
            return vLatest > vInstalled;
         }

         return InstalledVersion != LatestVersion;
      }
   }
}

public enum ProbePendingAction {
   None,
   Install,
   Update,
   Uninstall
}
