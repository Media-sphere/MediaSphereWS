using System.ComponentModel.DataAnnotations;

namespace WawacitySourcePlugin;

public class WawacityConfig {
   [Display(
      Name = "Base URL",
      Description = "Current Wawacity domain URL (once set properly, it updates automatically).",
      Prompt = "https://www.wawacity.xxx/")]
   public string BaseUrl { get; set; } = string.Empty;
}
