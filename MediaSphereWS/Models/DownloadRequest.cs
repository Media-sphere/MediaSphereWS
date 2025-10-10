using System.ComponentModel.DataAnnotations;
using MediaSphereCore.Links;

namespace MediaSphereWS.Models;

public class DownloadRequest {
   [Required]
   public required MediaLink Link { get; set; }

   [Required]
   public required string TargetPath { get; set; }
}
