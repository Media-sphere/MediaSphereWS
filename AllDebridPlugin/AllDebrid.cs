using System.Collections.Concurrent;
using AllDebridNET;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Debriders;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;

namespace AllDebridPlugin;

public class AllDebrid : IDebriderPlugin, IConfigurablePlugin<AllDebridConfig>, IAsyncInitializable {
    public string Name => "AllDebrid";
    public AllDebridConfig Config { get; private set; } = new();
    public bool IsReady => !string.IsNullOrWhiteSpace(Config.ApiKey);

    private readonly ILogger<AllDebrid> _logger;
    private AllDebridNETClient _client;
    private readonly AsyncRetryPolicy _retryPolicy;
    private readonly ConcurrentDictionary<string, Host> _supportedHosts = new();

    public AllDebrid(ILogger<AllDebrid> logger) {
        _logger = logger;
        _client = new AllDebridNETClient(Config.Agent, Config.ApiKey);
        _retryPolicy = Policy.Handle<Exception>().WaitAndRetryAsync(10, _ => TimeSpan.FromSeconds(5));
    }

    public void UpdateConfig(AllDebridConfig config) {
        this.Config = config;
        _client = new AllDebridNETClient(this.Config.Agent, this.Config.ApiKey);
        _logger.LogInformation("AllDebrid plugin configuration updated.");
    }

    public async Task InitializeAsync() {
        _logger.LogInformation("Initializing AllDebrid plugin...");
        if (!IsReady) {
            _logger.LogWarning("AllDebrid plugin is not configured. Please provide an API key.");
            return;
        }
        await UpdateHostCacheAsync();
    }

    public bool CanDebride(MediaLink link) {
        if (!IsReady || string.IsNullOrEmpty(link.Url) || !Uri.TryCreate(link.Url, UriKind.Absolute, out var uri)) {
            return false;
        }
        return _supportedHosts.ContainsKey(uri.Host);
    }

    public async Task<MediaBase> DebrideAsync(MediaBase media) {
        _logger.LogInformation("Starting debriding process for {Title}", media.Title);
        List<MediaLink> debridedLinks = new List<MediaLink>();

        // TODO: Implémenter la logique de boucle sur media.Links, batching, etc.

        // Simulation
        foreach (MediaLink link in media.Links) {
            if (CanDebride(link)) {
                await Task.Delay(500);
                debridedLinks.Add(new MediaLink { Url = $"https://debrided.link/{Guid.NewGuid()}", Protocol = LinkProtocol.Direct });
            }
        }

        // Crée une copie du média et remplace les liens
        media.Links = debridedLinks;
        return media;
    }

    private async Task UpdateHostCacheAsync() {
        // ... (logique existante)
    }
}
