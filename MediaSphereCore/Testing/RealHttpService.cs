using MediaSphereCore.Services;

namespace MediaSphereCore.Testing;

public sealed class RealHttpService : IHttpService, IDisposable {
   private readonly HttpClient _client;

   public string UserAgent { get; }

   public RealHttpService(string? userAgent = null) {
      UserAgent = userAgent ?? "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:159.0) Gecko/20100101 Firefox/159.0";
      _client = new HttpClient {
         Timeout = TimeSpan.FromSeconds(30)
      };
      _client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
   }

   public Task<HttpResponseMessage> GetAsync(string url) => _client.GetAsync(url);
   public Task<HttpResponseMessage> GetAsync(Uri uri) => _client.GetAsync(uri);
   public Task<byte[]> GetBytesAsync(string url) => _client.GetByteArrayAsync(url);
   public Task<string> GetStringAsync(string url) => _client.GetStringAsync(url);

   public void Dispose() {
      _client.Dispose();
   }
}
