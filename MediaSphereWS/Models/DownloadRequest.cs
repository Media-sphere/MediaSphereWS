using System.ComponentModel.DataAnnotations;
using MediaSphereCore.Media;

namespace MediaSphereWS.Models;

public class DownloadRequest {
   [Required]
   public required MediaBase Media { get; set; }

   [Required]
   public required string TargetPath { get; set; }

   public Guid TrackingId { get; set; }
}
