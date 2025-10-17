using System.Collections.Concurrent;
using System.Text.Json;
using AllDebridNET;
using AllDebridNET.Models;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Services;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;

namespace AllDebridPlugin;

public class AllDebrid : IDebriderPlugin, IConfigurablePlugin<AllDebridConfig>, IAsyncInitializable {
    public string Name => "AllDebrid";
    public bool IsReady { get; private set; }
    public AllDebridConfig Config { get; set; } = new();

    private readonly ILogger<AllDebrid> _logger;
    private readonly IPluginService _pluginService;
    private AllDebridNETClient _client;
    private readonly AsyncRetryPolicy _retryPolicy;
    private readonly ConcurrentDictionary<string, Host> _supportedHosts = new();

    public AllDebrid(ILogger<AllDebrid> logger, IPluginService pluginService) {
        _logger = logger;
        _pluginService = pluginService;
        _client = new AllDebridNETClient(Config.Agent, Config.ApiKey);
        _retryPolicy = Policy.Handle<AllDebridException>(ex => ex.Message.Contains("REDIRECTOR_ERROR")).WaitAndRetryAsync(3, _ => TimeSpan.FromSeconds(5));
    }

    public async Task InitializeAsync() {
        _logger.LogInformation("Initializing AllDebrid plugin...");
        IsReady = !string.IsNullOrWhiteSpace(Config.ApiKey);
        if (!IsReady) {
            _logger.LogWarning("AllDebrid plugin is not configured. Please provide an API key.");
            return;
        }
      _client = new AllDebridNETClient(Config.Agent, Config.ApiKey);
      await UpdateHostCacheAsync();
    }

    // ... reste des méthodes ...

    public bool CanDebride(MediaLink link) {
        if (!IsReady || string.IsNullOrEmpty(link.Url) || !Uri.TryCreate(link.Url, UriKind.Absolute, out Uri? uri)) {
            return false;
        }
        return _supportedHosts.ContainsKey(uri.Host);
    }

    public async Task<MediaBase> DebrideAsync(MediaBase media) {
        // ... Logique à venir ...
        return media;
    }

    private async Task UpdateHostCacheAsync() {
        // ... Logique à venir ...
    }
}
