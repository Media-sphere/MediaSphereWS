using System.Net;
using System.Net.Http.Headers;
using MediaSphereWS.Infrastructure.Downloading;

namespace MediaSphereWS.Tests.Infrastructure;

public class DownloaderTests : IDisposable {
   private readonly string _tempDir;

   public DownloaderTests() {
      _tempDir = Path.Combine(Path.GetTempPath(), $"ms_dl_tests_{Guid.NewGuid():N}");
      Directory.CreateDirectory(_tempDir);
   }

   public void Dispose() {
      try {
         if (Directory.Exists(_tempDir)) {
            Directory.Delete(_tempDir, recursive: true);
         }
      } catch {
         // Ignore cleanup issues on temp folder
      }
   }

   private static byte[] CreateDeterministicPayload(int size) {
      byte[] data = new byte[size];
      Random rng = new(42);
      rng.NextBytes(data);
      return data;
   }

   [Fact]
   public async Task DownloadAsync_MultiConnectionWithRamCache_ShouldWriteExactFileAndReleaseRam() {
      byte[] payload = CreateDeterministicPayload(2 * 1024 * 1024); // 2 MB
      using var handler = new MockRangeHttpHandler(payload, supportsRanges: true);
      using var client = new HttpClient(handler);

      string destPath = Path.Combine(_tempDir, "cached_multi.bin");
      var settings = new DownloaderSettings {
         Parallel = 4,
         CacheSizeBytes = 512 * 1024, // 512 KB RAM cache (forces multiple flushes)
         MinMultiConnectionSizeBytes = 256 * 1024,
         UpdateTime = 100
      };

      bool startedFired = false;
      bool completedFired = false;
      int connectionCount = 0;

      using var downloader = new Downloader("https://example.test/file.bin", destPath, settings, client);
      downloader.OnStarted += e => {
         startedFired = true;
         connectionCount = e.ConnectionCount;
      };
      downloader.OnCompleted += _ => completedFired = true;

      await downloader.DownloadAsync(TestContext.Current.CancellationToken);

      Assert.True(startedFired);
      Assert.True(completedFired);
      Assert.Equal(4, connectionCount);
      Assert.Equal(DownloadLifecycleState.Completed, downloader.State);
      Assert.Equal(0, downloader.CachedBytesInRam);
      Assert.False(File.Exists(destPath + ".msdl"));

      byte[] actual = await File.ReadAllBytesAsync(destPath, TestContext.Current.CancellationToken);
      Assert.Equal(payload, actual);
   }

   [Fact]
   public async Task DownloadAsync_DirectDiskMode_CacheDisabled_ShouldWriteExactFile() {
      byte[] payload = CreateDeterministicPayload(1500 * 1024); // 1.5 MB
      using var handler = new MockRangeHttpHandler(payload, supportsRanges: true);
      using var client = new HttpClient(handler);

      string destPath = Path.Combine(_tempDir, "direct_ssd.bin");
      var settings = new DownloaderSettings {
         Parallel = 4,
         CacheSizeGb = 0, // Disabled (SSD mode)
         MinMultiConnectionSizeBytes = 256 * 1024
      };

      using var downloader = new Downloader("https://example.test/file.bin", destPath, settings, client);
      await downloader.DownloadAsync(TestContext.Current.CancellationToken);

      Assert.Equal(DownloadLifecycleState.Completed, downloader.State);
      Assert.Equal(0, downloader.CachedBytesInRam);
      Assert.Equal(payload, await File.ReadAllBytesAsync(destPath, TestContext.Current.CancellationToken));
   }

   [Fact]
   public async Task DownloadAsync_ResumeMissingBytesAfterRestart_WhenHostSupportsRanges() {
      byte[] payload = CreateDeterministicPayload(1024 * 1024); // 1 MB
      using var handler = new MockRangeHttpHandler(payload, supportsRanges: true);
      using var client = new HttpClient(handler);

      string destPath = Path.Combine(_tempDir, "resumed.bin");
      // Simulate first 400 KB already written before a restart
      int preExistingBytes = 400 * 1024;
      await File.WriteAllBytesAsync(destPath, payload[..preExistingBytes], TestContext.Current.CancellationToken);

      bool isResumed = false;
      var settings = new DownloaderSettings {
         Parallel = 2,
         CacheSizeGb = 0,
         EnableResume = true,
         MinMultiConnectionSizeBytes = 256 * 1024
      };

      using var downloader = new Downloader("https://example.test/file.bin", destPath, settings, client);
      downloader.OnStarted += e => isResumed = e.IsResumedFromDisk;

      await downloader.DownloadAsync(TestContext.Current.CancellationToken);

      Assert.True(isResumed);
      Assert.Equal(payload, await File.ReadAllBytesAsync(destPath, TestContext.Current.CancellationToken));
      Assert.True(handler.TotalBytesServed <= payload.Length - preExistingBytes + 1,
         $"Expected <= {payload.Length - preExistingBytes + 1} bytes served, got {handler.TotalBytesServed}");
   }

   [Fact]
   public async Task DownloadAsync_NonRangeHost_ShouldRestartFromBeginningWhenPartialFileExists() {
      byte[] payload = CreateDeterministicPayload(512 * 1024);
      using var handler = new MockRangeHttpHandler(payload, supportsRanges: false);
      using var client = new HttpClient(handler);

      string destPath = Path.Combine(_tempDir, "no_range.bin");
      await File.WriteAllBytesAsync(destPath, new byte[100 * 1024], TestContext.Current.CancellationToken);

      bool isResumed = true;
      var settings = new DownloaderSettings {
         Parallel = 4,
         CacheSizeBytes = 128 * 1024,
         EnableResume = true
      };

      using var downloader = new Downloader("https://example.test/file.bin", destPath, settings, client);
      downloader.OnStarted += e => isResumed = e.IsResumedFromDisk;

      await downloader.DownloadAsync(TestContext.Current.CancellationToken);

      Assert.False(isResumed);
      Assert.Equal(payload, await File.ReadAllBytesAsync(destPath, TestContext.Current.CancellationToken));
   }

   [Fact]
   public async Task DownloadAsync_PauseAndResume_ShouldFireEventsAndCompleteIntact() {
      var ct = TestContext.Current.CancellationToken;
      byte[] payload = CreateDeterministicPayload(512 * 1024);
      using var handler = new MockRangeHttpHandler(payload, supportsRanges: true, readDelayMs: 15);
      using var client = new HttpClient(handler);

      string destPath = Path.Combine(_tempDir, "pause_resume.bin");
      var settings = new DownloaderSettings {
         Parallel = 1,
         CacheSizeBytes = 128 * 1024,
         UpdateTime = 100
      };

      bool pausedFired = false;
      bool resumedFired = false;

      using var downloader = new Downloader("https://example.test/file.bin", destPath, settings, client);
      downloader.OnPaused += _ => pausedFired = true;
      downloader.OnResumed += _ => resumedFired = true;

      Task downloadTask = downloader.DownloadAsync(ct);

      await Task.Delay(50, ct);
      await downloader.PauseAsync();
      Assert.True(pausedFired);
      Assert.Equal(DownloadLifecycleState.Paused, downloader.State);

      await Task.Delay(50, ct);
      await downloader.ResumeAsync();
      Assert.True(resumedFired);

      await downloadTask;

      Assert.Equal(DownloadLifecycleState.Completed, downloader.State);
      Assert.Equal(payload, await File.ReadAllBytesAsync(destPath, ct));
   }

   [Fact]
   public async Task DownloadAsync_TransientNetworkFailure_ShouldRetryAndRecover() {
      byte[] payload = CreateDeterministicPayload(512 * 1024);
      using var handler = new MockRangeHttpHandler(payload, supportsRanges: true, failFirstNGetRequests: 2);
      using var client = new HttpClient(handler);

      string destPath = Path.Combine(_tempDir, "retry_recover.bin");
      var settings = new DownloaderSettings {
         Parallel = 1,
         CacheSizeGb = 0,
         RetryTimeout = 15_000,
         MaxRetries = 5
      };

      int retryEvents = 0;
      using var downloader = new Downloader("https://example.test/file.bin", destPath, settings, client);
      downloader.OnRetrying += _ => Interlocked.Increment(ref retryEvents);

      await downloader.DownloadAsync(TestContext.Current.CancellationToken);

      Assert.True(retryEvents >= 2);
      Assert.Equal(DownloadLifecycleState.Completed, downloader.State);
      Assert.Equal(payload, await File.ReadAllBytesAsync(destPath, TestContext.Current.CancellationToken));
   }

   [Fact]
   public async Task DownloadAsync_PersistentNetworkFailure_ShouldFailAfterRetryTimeout() {
      byte[] payload = CreateDeterministicPayload(64 * 1024);
      using var handler = new MockRangeHttpHandler(payload, supportsRanges: true, failFirstNGetRequests: 100);
      using var client = new HttpClient(handler);

      string destPath = Path.Combine(_tempDir, "retry_timeout.bin");
      var settings = new DownloaderSettings {
         Parallel = 1,
         CacheSizeGb = 0,
         RetryTimeout = 500,
         MaxRetries = 2
      };

      bool failedFired = false;
      using var downloader = new Downloader("https://example.test/file.bin", destPath, settings, client);
      downloader.OnFailed += _ => failedFired = true;

      await Assert.ThrowsAsync<TimeoutException>(() => downloader.DownloadAsync(TestContext.Current.CancellationToken));
      Assert.True(failedFired);
      Assert.Equal(DownloadLifecycleState.Failed, downloader.State);
   }

   private sealed class MockRangeHttpHandler(
      byte[] payload,
      bool supportsRanges,
      int failFirstNGetRequests = 0,
      int readDelayMs = 0) : HttpMessageHandler {
      private int _getRequests;
      private long _totalBytesServed;

      public long TotalBytesServed => Interlocked.Read(ref _totalBytesServed);

      protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
         if (request.Method == HttpMethod.Head) {
            var head = new HttpResponseMessage(HttpStatusCode.OK) {
               Content = new ByteArrayContent([])
            };
            head.Content.Headers.ContentLength = payload.Length;
            head.Headers.ETag = new EntityTagHeaderValue("\"test-etag-v1\"");
            if (supportsRanges) {
               head.Headers.AcceptRanges.Add("bytes");
            }
            return Task.FromResult(head);
         }

         int reqNum = Interlocked.Increment(ref _getRequests);
         if (reqNum <= failFirstNGetRequests) {
            throw new HttpRequestException("Simulated transient network drop");
         }

         if (supportsRanges && request.Headers.Range is not null) {
            var range = request.Headers.Range.Ranges.First();
            long from = range.From ?? 0;
            long to = range.To ?? (payload.Length - 1);
            if (to >= payload.Length) to = payload.Length - 1;
            int length = (int)(to - from + 1);

            Interlocked.Add(ref _totalBytesServed, length);

            var resp = new HttpResponseMessage(HttpStatusCode.PartialContent) {
               Content = new StreamContent(new ThrottledMemoryStream(payload, (int)from, length, readDelayMs))
            };
            resp.Content.Headers.ContentLength = length;
            resp.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, payload.Length);
            resp.Headers.ETag = new EntityTagHeaderValue("\"test-etag-v1\"");
            resp.Headers.AcceptRanges.Add("bytes");
            return Task.FromResult(resp);
         }

         Interlocked.Add(ref _totalBytesServed, payload.Length);
         var fullResp = new HttpResponseMessage(HttpStatusCode.OK) {
            Content = new StreamContent(new ThrottledMemoryStream(payload, 0, payload.Length, readDelayMs))
         };
         fullResp.Content.Headers.ContentLength = payload.Length;
         return Task.FromResult(fullResp);
      }
   }

   private sealed class ThrottledMemoryStream(byte[] buffer, int offset, int count, int readDelayMs) : Stream {
      private int _pos;

      public override bool CanRead => true;
      public override bool CanSeek => false;
      public override bool CanWrite => false;
      public override long Length => count;
      public override long Position { get => _pos; set => throw new NotSupportedException(); }

      public override async ValueTask<int> ReadAsync(Memory<byte> destination, CancellationToken cancellationToken = default) {
         if (_pos >= count) return 0;
         if (readDelayMs > 0) {
            await Task.Delay(readDelayMs, cancellationToken);
         }
         int toCopy = Math.Min(destination.Length, count - _pos);
         buffer.AsMemory(offset + _pos, toCopy).CopyTo(destination);
         _pos += toCopy;
         return toCopy;
      }

      public override int Read(byte[] dest, int destOffset, int destCount) {
         if (_pos >= count) return 0;
         int toCopy = Math.Min(destCount, count - _pos);
         Buffer.BlockCopy(buffer, offset + _pos, dest, destOffset, toCopy);
         _pos += toCopy;
         return toCopy;
      }

      public override void Flush() { }
      public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
      public override void SetLength(long value) => throw new NotSupportedException();
      public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
   }
}
