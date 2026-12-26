using MediaSphereCore.Media;

namespace MediaSphereWS.Models;

/// <summary>
/// Représente une requête de débridage dans la file DebridingChannel.
/// </summary>
public record DebridRequest(Guid TrackingId, MediaBase Media, string TargetPath, string? CustomFileName = null);
