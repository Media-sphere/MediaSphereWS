using MediaSphereCore.Services;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services.Plugins;

[RegisterSingleton]
public sealed class DefaultHttpService : IHttpService, IDisposable {
   private readonly HttpClient _client;
   private readonly ISettingsService _settingsService;

   public string UserAgent => _settingsService.Settings.UserAgent;

   public DefaultHttpService(ISettingsService settingsService) {
      _settingsService = settingsService;
      SocketsHttpHandler socketsHandler = new() {
         PooledConnectionLifetime = TimeSpan.FromMinutes(2)
      };
      _client = new HttpClient(new UserAgentMessageHandler(settingsService, socketsHandler)) {
         Timeout = TimeSpan.FromSeconds(30),
      };
   }

   public async Task<HttpResponseMessage> GetAsync(string url) => await _client.GetAsync(url);
   public async Task<HttpResponseMessage> GetAsync(Uri uri) => await _client.GetAsync(uri);
   public async Task<byte[]> GetBytesAsync(string url) => await _client.GetByteArrayAsync(url);
   public async Task<string> GetStringAsync(string url) => await _client.GetStringAsync(url);

   public void Dispose() {
      _client?.Dispose();
   }
}

/// <summary>
/// Garanti que le UserAgent est à jour pour chaque requête
/// </summary>
internal sealed class UserAgentMessageHandler(ISettingsService settingsService, HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler) {
   protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
      request.Headers.UserAgent.Clear();
      if (!string.IsNullOrWhiteSpace(settingsService.Settings.UserAgent)) {
         request.Headers.UserAgent.ParseAdd(settingsService.Settings.UserAgent);
      }
      return await base.SendAsync(request, cancellationToken);
   }
}