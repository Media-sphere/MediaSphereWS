using MediaSphereCore.Services;

// TODO : Charger des user agent automatiquement ici :
// https://jnrbsn.github.io/user-agents/user-agents.json

namespace MediaSphereWS.Services;
public class DefaultHttpService : IHttpService {

   private readonly HttpClient _client = new();

   public async Task<byte[]> GetBytesAsync(string url) => await _client.GetByteArrayAsync(url);

   public async Task<string> GetStringAsync(string url) => await _client.GetStringAsync(url);
}
