using System.ComponentModel.DataAnnotations;
using MediaSphereCore.Links;

namespace MediaSphereWS.Models;

public class DownloadRequest
{
    [Required]
    public MediaLink Link { get; set; }

    [Required]
    public string TargetPath { get; set; }
}
