using MediaSphereCore.Services;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services.Plugins;

[RegisterSingleton]
public class DefaultHttpService : IHttpService {
   private readonly HttpClient _client;
   private readonly ISettingsService _settingsService;

   public string UserAgent => _settingsService.Settings.UserAgent;

   public DefaultHttpService(ISettingsService settingsService) {
      _settingsService = settingsService;
      _client = new HttpClient {
         Timeout = TimeSpan.FromSeconds(30)
      };
   }

   /// <summary>
   /// Met à jour le user-agent avant d'envoyer une requête
   /// </summary>
   private void EnsureUserAgent() {
      _client.DefaultRequestHeaders.UserAgent.Clear();
      _client.DefaultRequestHeaders.Add("User-Agent", _settingsService.Settings.UserAgent);
   }

   public async Task<HttpResponseMessage> GetAsync(string url) {
      EnsureUserAgent();
      return await _client.GetAsync(url);
   }

   public async Task<HttpResponseMessage> GetAsync(Uri uri) {
      EnsureUserAgent();
      return await _client.GetAsync(uri);
   }

   public async Task<byte[]> GetBytesAsync(string url) {
      EnsureUserAgent();
      return await _client.GetByteArrayAsync(url);
   }

   public async Task<string> GetStringAsync(string url) {
      EnsureUserAgent();
      return await _client.GetStringAsync(url);
   }
}
