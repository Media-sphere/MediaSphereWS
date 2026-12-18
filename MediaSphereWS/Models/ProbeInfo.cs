namespace MediaSphereWS.Models;

public class ProbeInfo {
   // --- Données brutes (JSON) ---
   public string Id { get; set; } = string.Empty;
   public string Name { get; set; } = string.Empty;
   public string Description { get; set; } = string.Empty;
   public string Type { get; set; } = string.Empty; // "Sources" or "Debriders"
   public string LatestVersion { get; set; } = string.Empty;
   public List<ProbeVersion> Versions { get; set; } = [];

   // --- État et UI ---
   public string LogoUrl { get; set; } = string.Empty;
   public bool IsInstalled { get; set; }
   public string InstalledVersion { get; set; } = string.Empty;
   public bool IsReady { get; set; }
   public bool CanRestart { get; set; }
   public bool LoadError { get; set; }
   public string ServerVersion { get; set; } = string.Empty;
   public bool IsRestartPending { get; set; }
   public ProbePendingAction PendingAction { get; set; } = ProbePendingAction.None;

   // --- Cache pour les versions locales/serveur ---
   private Version? _parsedServerVersion;
   private Version ParsedServerVersion => _parsedServerVersion ??= TryParseVersion(ServerVersion);

   private Version? _parsedInstalledVersion;
   private Version ParsedInstalledVersion => _parsedInstalledVersion ??= TryParseVersion(InstalledVersion);

   // --- Logique métier ---

   /// <summary>
   /// Trouve la version la plus récente qui :
   /// 1. N'est pas dépréciée
   /// 2. Est compatible avec le serveur actuel
   /// </summary>
   public ProbeVersion? LatestCompatibleVersion => IsPluginDeprecated ? null : Versions
       .Where(v => !v.Deprecated && ParsedServerVersion >= v.ParsedMinServer)
       .OrderByDescending(v => v.ParsedVersion)
       .FirstOrDefault();

   public bool IsCompatible => LatestCompatibleVersion != null;

   /// <summary>
   /// Indique si une version compatible plus récente que celle installée existe.
   /// </summary>
   public bool HasUpdate => IsInstalled && LatestCompatibleVersion != null && LatestCompatibleVersion.ParsedVersion > ParsedInstalledVersion;

   /// <summary>
   /// Indique si la dernière version absolue est incompatible et qu'aucune 
   /// mise à jour compatible n'est possible par rapport à la version installée.
   /// </summary>
   public bool HasIncompatibleUpdateOnly => LatestVersion != LatestCompatibleVersion?.Version && LatestCompatibleVersion?.Version == InstalledVersion;

   /// <summary>
   /// Indique si la version actuellement installée est marquée comme dépréciée.
   /// </summary>
   public bool IsInstalledVersionDeprecated =>
       IsInstalled && Versions.FirstOrDefault(v => string.Equals(v.Version, InstalledVersion, StringComparison.OrdinalIgnoreCase))?.Deprecated == true;

   /// <summary>
   /// Indique si le plugin dans son ensemble n'est plus maintenu
   /// (sa dernière version est dépréciée, ou toutes ses versions le sont).
   /// </summary>
   public bool IsPluginDeprecated =>
       Versions.FirstOrDefault(v => string.Equals(v.Version, LatestVersion, StringComparison.OrdinalIgnoreCase))?.Deprecated == true ||
       (Versions.Count > 0 && Versions.All(v => v.Deprecated));

   /// <summary>
   /// Indique si la sonde est dépréciée (plugin non maintenu ou version installée dépréciée).
   /// </summary>
   public bool IsDeprecated => IsPluginDeprecated || IsInstalledVersionDeprecated;

   private static Version TryParseVersion(string v) =>
       Version.TryParse(v, out var result) ? result : new Version(0, 0);
}

public enum ProbePendingAction {
   None,
   Install,
   Update,
   Uninstall
}
