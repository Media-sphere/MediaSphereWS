using MediaSphereWS.Models;

namespace MediaSphereWS.Infrastructure.Storage;

public static class MediaPathValidator {
   public static MediaPathCheckResult Check(string path) {
      if (string.IsNullOrWhiteSpace(path)) {
         return new MediaPathCheckResult(MediaPathStatus.Error, path, "Path is empty.");
      }

      string fullPath;
      try {
         fullPath = Path.GetFullPath(path.Trim());
      } catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) {
         return new MediaPathCheckResult(MediaPathStatus.Error, path, $"Invalid path: {ex.Message}");
      }

      if (Directory.Exists(fullPath)) {
         string? writeError = TryWriteProbeFile(fullPath);
         return writeError is null
            ? new MediaPathCheckResult(MediaPathStatus.Ok, fullPath, "Directory exists and is writable.")
            : new MediaPathCheckResult(MediaPathStatus.Error, fullPath, $"Directory is not writable: {writeError}");
      }

      if (File.Exists(fullPath)) {
         return new MediaPathCheckResult(MediaPathStatus.Error, fullPath, "A file already exists at this path.");
      }

      string? ancestor = FindNearestExistingDirectory(fullPath);
      if (ancestor is null) {
         return new MediaPathCheckResult(MediaPathStatus.Error, fullPath, "Parent drive or root directory does not exist.");
      }

      string? ancestorWriteError = TryWriteProbeFile(ancestor);
      return ancestorWriteError is null
         ? new MediaPathCheckResult(
            MediaPathStatus.WillCreate,
            fullPath,
            "Will be created on download (parent writable).")
         : new MediaPathCheckResult(
            MediaPathStatus.Error,
            fullPath,
            $"Cannot create directory (parent not writable): {ancestorWriteError}");
   }

   private static string? FindNearestExistingDirectory(string path) {
      string? current = Path.GetDirectoryName(path);
      while (!string.IsNullOrEmpty(current)) {
         if (Directory.Exists(current)) {
            return current;
         }

         string? parent = Path.GetDirectoryName(current);
         if (parent == current) {
            break;
         }
         current = parent;
      }

      return null;
   }

   private static string? TryWriteProbeFile(string directory) {
      string probePath = Path.Combine(directory, $".mediasphere_write_test_{Guid.NewGuid():N}.tmp");
      try {
         using FileStream stream = new(
            probePath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 1,
            FileOptions.DeleteOnClose);
         return null;
      } catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or NotSupportedException) {
         return ex.Message;
      }
   }
}
