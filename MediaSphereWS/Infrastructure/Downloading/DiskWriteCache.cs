using Microsoft.Win32.SafeHandles;

namespace MediaSphereWS.Infrastructure.Downloading;

/// <summary>
/// Thread-safe disk writer with an optional bounded RAM cache.
/// When <see cref="MaxCacheBytes"/> is 0, writes go directly to disk concurrently via <see cref="RandomAccess"/>.
/// When <see cref="MaxCacheBytes"/> &gt; 0, blocks (64 KB each, avoiding LOH fragmentation) are buffered in RAM
/// and flushed sequentially sorted by file offset when the threshold is reached or on explicit flush.
/// </summary>
internal sealed class DiskWriteCache : IDisposable {
   private sealed class CachedBlock(int chunkIndex, long fileOffset, byte[] data, int length) {
      public int ChunkIndex { get; } = chunkIndex;
      public long FileOffset { get; } = fileOffset;
      public byte[]? Data { get; set; } = data;
      public int Length { get; } = length;
   }

   private readonly SafeFileHandle _fileHandle;
   private readonly Action<int, long>? _onChunkFlushed;
   private readonly Lock _queueLock = new();
   private readonly SemaphoreSlim _flushLock = new(1, 1);

   private List<CachedBlock> _pendingBlocks = [];
   private long _currentCachedBytes;
   private long _peakCachedBytes;
   private bool _disposed;

   public long MaxCacheBytes { get; }
   public bool IsCacheEnabled => MaxCacheBytes > 0;
   public long CurrentCachedBytes => Interlocked.Read(ref _currentCachedBytes);
   public long PeakCachedBytes => Interlocked.Read(ref _peakCachedBytes);

   public DiskWriteCache(SafeFileHandle fileHandle, long maxCacheBytes, Action<int, long>? onChunkFlushed = null) {
      _fileHandle = fileHandle;
      MaxCacheBytes = Math.Max(0, maxCacheBytes);
      _onChunkFlushed = onChunkFlushed;
   }

   public async ValueTask WriteAsync(int chunkIndex, long fileOffset, ReadOnlyMemory<byte> data, CancellationToken ct) {
      if (data.Length == 0) return;

      if (!IsCacheEnabled) {
         // Direct write to disk (optimal for SSDs, lock-free concurrent random access)
         await RandomAccess.WriteAsync(_fileHandle, data, fileOffset, ct).ConfigureAwait(false);
         _onChunkFlushed?.Invoke(chunkIndex, fileOffset + data.Length);
         return;
      }

      // Copy into a dedicated SOH block (<= 64 KB so it never hits the LOH)
      byte[] copy = GC.AllocateUninitializedArray<byte>(data.Length);
      data.Span.CopyTo(copy);

      bool shouldFlush;
      lock (_queueLock) {
         _pendingBlocks.Add(new CachedBlock(chunkIndex, fileOffset, copy, data.Length));
         long newSize = Interlocked.Add(ref _currentCachedBytes, data.Length);
         if (newSize > _peakCachedBytes) {
            _peakCachedBytes = newSize;
         }
         shouldFlush = newSize >= MaxCacheBytes;
      }

      if (shouldFlush) {
         await FlushAsync(ct).ConfigureAwait(false);
      }
   }

   public async Task FlushAsync(CancellationToken ct) {
      if (!IsCacheEnabled) return;

      await _flushLock.WaitAsync(ct).ConfigureAwait(false);
      try {
         List<CachedBlock> toFlush;
         lock (_queueLock) {
            if (_pendingBlocks.Count == 0) return;
            toFlush = _pendingBlocks;
            _pendingBlocks = [];
         }

         // Sort by file offset so disk writes are sequential (huge speedup on HDDs)
         toFlush.Sort(static (a, b) => a.FileOffset.CompareTo(b.FileOffset));

         Dictionary<int, long> maxEndByChunk = [];
         long flushedBytes = 0;

         foreach (CachedBlock block in toFlush) {
            if (block.Data is null) continue;
            await RandomAccess.WriteAsync(_fileHandle, block.Data.AsMemory(0, block.Length), block.FileOffset, ct).ConfigureAwait(false);
            flushedBytes += block.Length;

            long endPos = block.FileOffset + block.Length;
            if (!maxEndByChunk.TryGetValue(block.ChunkIndex, out long existingEnd) || endPos > existingEnd) {
               maxEndByChunk[block.ChunkIndex] = endPos;
            }

            // Immediately release reference to the byte array for GC
            block.Data = null;
         }

         Interlocked.Add(ref _currentCachedBytes, -flushedBytes);
         toFlush.Clear();
         toFlush.TrimExcess();

         if (_onChunkFlushed is not null) {
            foreach (var (chunkIndex, endPos) in maxEndByChunk) {
               _onChunkFlushed(chunkIndex, endPos);
            }
         }
      } finally {
         _flushLock.Release();
      }
   }

   /// <summary>
   /// Drops any unflushed in-memory blocks (e.g., on cancel/error/dispose) so they are immediately eligible for GC.
   /// </summary>
   public void ClearMemory() {
      lock (_queueLock) {
         foreach (var block in _pendingBlocks) {
            block.Data = null;
         }
         _pendingBlocks.Clear();
         _pendingBlocks.TrimExcess();
         Interlocked.Exchange(ref _currentCachedBytes, 0);
      }
   }

   public void Dispose() {
      if (_disposed) return;
      _disposed = true;
      ClearMemory();
      _flushLock.Dispose();
   }
}
