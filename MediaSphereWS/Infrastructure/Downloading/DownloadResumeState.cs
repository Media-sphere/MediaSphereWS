using System.Text.Json;

namespace MediaSphereWS.Infrastructure.Downloading;

internal sealed class DownloadResumeState {
   public string Url { get; set; } = string.Empty;
   public long TotalBytes { get; set; }
   public string? ETag { get; set; }
   public DateTimeOffset? LastModified { get; set; }
   public bool SupportsRanges { get; set; }
   public List<ChunkResumeState> Chunks { get; set; } = [];

   public static string GetStateFilePath(string destinationPath) => destinationPath + ".msdl";

   public static DownloadResumeState? TryLoad(string destinationPath) {
      string statePath = GetStateFilePath(destinationPath);
      if (!File.Exists(statePath)) return null;

      try {
         string json = File.ReadAllText(statePath);
         return JsonSerializer.Deserialize<DownloadResumeState>(json);
      } catch {
         return null;
      }
   }

   public void Save(string destinationPath) {
      string statePath = GetStateFilePath(destinationPath);
      string tempPath = statePath + ".tmp";
      string json = JsonSerializer.Serialize(this);
      File.WriteAllText(tempPath, json);
      File.Move(tempPath, statePath, overwrite: true);
   }

   public static void TryDelete(string destinationPath) {
      string statePath = GetStateFilePath(destinationPath);
      try {
         if (File.Exists(statePath)) File.Delete(statePath);
         string tempPath = statePath + ".tmp";
         if (File.Exists(tempPath)) File.Delete(tempPath);
      } catch {
         // Best effort cleanup
      }
   }
}

internal sealed class ChunkResumeState {
   public int Index { get; set; }
   public long Start { get; set; }
   public long End { get; set; }
   public long FlushedBytes { get; set; }

   public long Length => End >= Start ? (End - Start + 1) : 0;
   public long NextOffset => Start + FlushedBytes;
   public bool IsCompleted => FlushedBytes >= Length;
}
