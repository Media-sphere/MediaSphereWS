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
   public bool HasUpdate => !string.IsNullOrEmpty(InstalledVersion) && InstalledVersion != LatestVersion;
}
