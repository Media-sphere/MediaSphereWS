using MediaSphereWS.Infrastructure.Downloading;
using MediaSphereWS.Models.Preferences;

namespace MediaSphereWS.Models;

public class AppSettings {
   public const string SectionName = "MediaSphere";
   public DownloaderSettings Downloader { get; set; } = new DownloaderSettings();
   public MediaPreferencesSettings Preferences { get; set; } = new MediaPreferencesSettings();
   public List<string> ObservatoryUrls { get; set; } = ["https://raw.githubusercontent.com/Media-sphere/Observatory/master/almanac.json"];
   public string UserAgent { get; set; } = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
   public string UserAgentUpdateUrl { get; set; } = "https://jnrbsn.github.io/user-agents/user-agents.json";
}
