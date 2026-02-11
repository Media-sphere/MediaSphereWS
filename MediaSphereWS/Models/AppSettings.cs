using DownloaderNET;

namespace MediaSphereWS.Models;

public class AppSettings {
   public const string SectionName = "MediaSphere";
   public DownloaderSettings Downloader { get; set; } = new DownloaderSettings();
   public string Language { get; set; } = "en";
}

public class DownloaderSettings : Settings {
   public DownloaderSettings() {
      Parallel = 8;
      BufferSize = 4096;
      UpdateTime = 1000;
      Timeout = 30000;
   }
}
