using MediaSphereCore.Enums;
using MediaSphereCore.Helpers;
using MediaSphereWS.Models;

namespace MediaSphereWS.Components.Pages.Downloads;

public sealed class DownloadEntry {
   public required string Key { get; init; }
   public required string Title { get; init; }
   public required string SourceName { get; init; }
   public required MediaType MediaType { get; init; }
   public string? Image { get; init; }
   public int? SeasonNumber { get; init; }
   public required List<DownloadProgressInfo> Episodes { get; init; }

   public bool IsGroup => SeasonNumber.HasValue && Episodes.Count > 1;
   public bool IsActive => Episodes.Any(DownloadDisplayHelpers.IsItemActive);
   public int CompletedCount => Episodes.Count(e => e.Status == DownloadStatus.Completed);
   public int ErrorCount => Episodes.Count(e => e.Status == DownloadStatus.Error);
   public double GlobalProgress => Episodes.Count == 0
      ? 0
      : Episodes.Average(e => e.Status == DownloadStatus.Completed ? 100.0 : Math.Clamp(e.Progress, 0, 100));
   public double TotalSpeed => Episodes.Where(e => e.Status == DownloadStatus.Downloading).Sum(e => e.Speed);
   public long TotalDownloadedBytes => Episodes.Sum(e => e.DownloadedSize);
   public long TotalBytes => Episodes.Sum(e => e.TotalSize);

   public DownloadStatus Status {
      get {
         if (Episodes.Any(e => e.Status == DownloadStatus.Downloading)) return DownloadStatus.Downloading;
         if (Episodes.Any(e => e.Status == DownloadStatus.Debriding)) return DownloadStatus.Debriding;
         if (Episodes.Any(e => e.Status == DownloadStatus.Queued)) return DownloadStatus.Queued;
         if (Episodes.Any(e => e.Status == DownloadStatus.Paused)) return DownloadStatus.Paused;
         if (Episodes.All(e => e.Status == DownloadStatus.Completed)) return DownloadStatus.Completed;
         if (Episodes.Any(e => e.Status == DownloadStatus.Error)) return DownloadStatus.Error;
         return DownloadStatus.Canceled;
      }
   }

   public string ErrorTooltip => string.Join(", ",
      Episodes.Where(e => e.Status == DownloadStatus.Error)
              .Select(e => e.EpisodeNumber.HasValue
                 ? $"E{e.EpisodeNumber.Value:D2}: {e.ErrorMessage ?? "Error"}"
                 : (e.ErrorMessage ?? "Error")));
}

internal static class DownloadDisplayHelpers {
   public static bool IsItemActive(DownloadProgressInfo d) =>
      d.Status is DownloadStatus.Downloading or DownloadStatus.Debriding or DownloadStatus.Queued or DownloadStatus.Paused;

   public static string GetStatusColorClass(DownloadStatus status) => status switch {
      DownloadStatus.Downloading => "text-cyan-300",
      DownloadStatus.Debriding => "text-amber-300",
      DownloadStatus.Completed => "text-emerald-400",
      DownloadStatus.Error => "text-red-400",
      DownloadStatus.Paused => "text-slate-400",
      DownloadStatus.Canceled => "text-slate-500",
      _ => "text-slate-300"
   };

   public static string GetStatusIcon(DownloadStatus status) => status switch {
      DownloadStatus.Downloading => "fa-solid fa-arrow-down animate-bounce",
      DownloadStatus.Debriding => "fa-solid fa-wand-magic-sparkles animate-pulse",
      DownloadStatus.Completed => "fa-solid fa-circle-check",
      DownloadStatus.Error => "fa-solid fa-circle-exclamation",
      DownloadStatus.Paused => "fa-solid fa-pause",
      DownloadStatus.Canceled => "fa-solid fa-ban",
      _ => "fa-solid fa-clock"
   };

   public static string GetPlaceholderIcon(MediaType type) => type switch {
      MediaType.Movie or MediaType.Video => "fa-film",
      MediaType.Series or MediaType.Episode => "fa-tv",
      MediaType.Anime => "fa-dragon",
      MediaType.Book => "fa-book",
      MediaType.Music => "fa-music",
      MediaType.Software => "fa-microchip",
      _ => "fa-layer-group"
   };

   public static string FormatBytes(long bytes) => ByteSizeHelper.Format(bytes);

   public static string FormatSpeed(double bytesPerSecond) => FormatBytes((long)bytesPerSecond) + "/s";
}
