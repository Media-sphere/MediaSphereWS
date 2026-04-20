namespace MediaSphereWS.Models;

public class ProbeVersion {
   public string Version { get; set; } = string.Empty;
   public string MinServerVersion { get; set; } = string.Empty;
   public bool Deprecated { get; set; }
   public DateTime ReleaseDate { get; set; }
   public string DownloadUrl { get; set; } = string.Empty;

   // --- Lazy Loading des objets Version ---
   private Version? _parsedVersion;
   public Version ParsedVersion => _parsedVersion ??= TryParseVersion(Version);

   private Version? _parsedMinServer;
   public Version ParsedMinServer => _parsedMinServer ??= TryParseVersion(MinServerVersion);

   private static Version TryParseVersion(string v) =>
       System.Version.TryParse(v, out var result) ? result : new Version(0, 0);
}
