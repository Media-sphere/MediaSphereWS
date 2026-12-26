using MediaSphereWS.Infrastructure.Downloading;
using MediaSphereWS.Models.Preferences;

namespace MediaSphereWS.Models;

public class AppSettings {
   public const string SectionName = "MediaSphere";
   public DownloaderSettings Downloader { get; set; } = new DownloaderSettings();
   public MediaPreferencesSettings Preferences { get; set; } = new MediaPreferencesSettings();
   public MediaPathsSettings MediaPaths { get; set; } = new MediaPathsSettings();
   public MediaOrganizationSettings Organization { get; set; } = new MediaOrganizationSettings();
   public List<string> ObservatoryUrls { get; set; } = ["https://raw.githubusercontent.com/Media-sphere/Observatory/master/almanac.json"];
   public string UserAgent { get; set; } = string.Empty;
   public string UserAgentUpdateUrl { get; set; } = "https://jnrbsn.github.io/user-agents/user-agents.json";
}
