namespace MediaSphereWS.Models;

public class ProbeInfo {
   public string Id { get; set; } = string.Empty;
   public string Name { get; set; } = string.Empty;
   public string Description { get; set; } = string.Empty;
   public string Type { get; set; } = string.Empty; // "Sources" or "Debriders"
   public string LatestVersion { get; set; } = string.Empty;
   public List<ProbeVersion> Versions { get; set; } = [];

   // Always get the true latest version from the list
   public string ActualLatestVersion => Versions
      .Select(v => Version.TryParse(v.Version, out var ver) ? ver : new Version(0, 0))
      .OrderByDescending(v => v)
      .FirstOrDefault()?.ToString(3) ?? LatestVersion;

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
         var latestVersionInfo = Versions.OrderByDescending(v => Version.TryParse(v.Version, out var ver) ? ver : new Version(0, 0)).FirstOrDefault();
         if (latestVersionInfo == null || string.IsNullOrEmpty(ServerVersion)) return true;

         if (Version.TryParse(ServerVersion, out var vServer) && Version.TryParse(latestVersionInfo.MinServerVersion, out var vMin)) {
            return vServer >= vMin;
         }
         return true;
      }
   }

   public bool HasUpdate {
      get {
         if (string.IsNullOrEmpty(InstalledVersion)) return false;
         var latest = ActualLatestVersion;
         if (string.IsNullOrEmpty(latest)) return false;

         if (Version.TryParse(InstalledVersion, out var vInstalled) && Version.TryParse(latest, out var vLatest)) {
            return vLatest > vInstalled;
         }

         return InstalledVersion != latest;
      }
   }
}

public enum ProbePendingAction {
   None,
   Install,
   Update,
   Uninstall
}
