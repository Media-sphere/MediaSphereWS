using System.ComponentModel.DataAnnotations;

namespace NyaaSourcePlugin;

public class NyaaConfig {
   [Display(
      Name = "Uploader Username",
      Description = "Optional Nyaa.si uploader username to filter search and latest torrents. Leave empty to search all uploaders.",
      Prompt = "Tsundere-Raws")]
   public string? User { get; set; } = "Tsundere-Raws";
}
