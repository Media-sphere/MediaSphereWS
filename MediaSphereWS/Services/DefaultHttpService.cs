using MediaSphereCore.Services;

// TODO : Charger des user agent automatiquement ici :
// https://jnrbsn.github.io/user-agents/user-agents.json

namespace MediaSphereWS.Services;
public class DefaultHttpService : IHttpService {

   private readonly HttpClient _client;

   public DefaultHttpService() {
      _client = new HttpClient();
      // Au demmarage du serveur, vérifier la liste provenant d'ici :
      // https://jnrbsn.github.io/user-agents/user-agents.json
      _client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/139.0.0.0 Safari/537.36 Edg/139.0.0.0");
   }

   public async Task<byte[]> GetBytesAsync(string url) => await _client.GetByteArrayAsync(url);

   public async Task<string> GetStringAsync(string url) => await _client.GetStringAsync(url);
}
