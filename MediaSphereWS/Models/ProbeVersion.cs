namespace MediaSphereWS.Models;

public class ProbeVersion {
   public string Version { get; set; } = string.Empty;
   public string MinServerVersion { get; set; } = string.Empty;
   public bool Deprecated { get; set; }
   public DateTime ReleaseDate { get; set; }
   public string DownloadUrl { get; set; } = string.Empty;
}
