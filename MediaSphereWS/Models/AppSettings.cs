using DownloaderNET;

namespace MediaSphereWS.Models;

public class AppSettings {
   public const string SectionName = "MediaSphere";
   public DownloaderSettings Downloader { get; set; } = new DownloaderSettings();
   public List<string> ObservatoryUrls { get; set; } = [ "https://raw.githubusercontent.com/Media-sphere/Observatory/master/almanac.json" ];
   public string UserAgent { get; set; } = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
   public string UserAgentUpdateUrl { get; set; } = "https://jnrbsn.github.io/user-agents/user-agents.json";
}

public class DownloaderSettings : Settings {
   public DownloaderSettings() {
      Parallel = 8;
      BufferSize = 4096;
      UpdateTime = 1000;
      Timeout = 30000;
   }
}
