using MediaSphereCore.Links;

namespace MediaSphereWS.Models;

/// <summary>
/// Représente une requête de téléchargement résolue dans la file DownloadChannel.
/// </summary>
public record DownloadRequest(Guid Id, MediaLink Link, string TargetPath, string? CustomFileName = null);
