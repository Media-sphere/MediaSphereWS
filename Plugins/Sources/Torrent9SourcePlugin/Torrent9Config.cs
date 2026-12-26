using System.ComponentModel.DataAnnotations;

namespace Torrent9SourcePlugin;

public class Torrent9Config {
   [Display(
      Name = "Base URL",
      Description = "Current Torrent9 domain URL (e.g. https://torrent9.rocks).",
      Prompt = "https://torrent9.rocks")]
   public string BaseUrl { get; set; } = "https://torrent9.rocks";
}
