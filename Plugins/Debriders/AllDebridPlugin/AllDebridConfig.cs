using System.ComponentModel.DataAnnotations;

namespace AllDebridPlugin;

public class AllDebridConfig {
   [Display(
      Name = "API Key",
      Description = "Your personal AllDebrid API key used to authenticate debrid requests.",
      Prompt = "Enter your AllDebrid API key")]
   public string ApiKey { get; set; } = string.Empty;

   [Display(
      Name = "Agent Name",
      Description = "Application identifier sent to the AllDebrid API.",
      Prompt = "MediaSphere")]
   public string Agent { get; set; } = "MediaSphere";

   [Display(
      Name = "Max Magnet Count",
      Description = "Maximum number of magnets kept in your AllDebrid account before old ones are cleaned up.",
      Prompt = "500")]
   public int MaxMagnetCount { get; set; } = 500;
}
