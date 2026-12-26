namespace MediaSphereWS.Models;

public enum MediaPathStatus {
   Ok,
   WillCreate,
   Error
}

public sealed record MediaPathCheckResult(
   MediaPathStatus Status,
   string ResolvedPath,
   string Message);
