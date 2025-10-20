using AllDebridNET;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Services;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;

namespace AllDebridPlugin;

public class AllDebrid : IDebriderPlugin, IConfigurablePlugin<AllDebridConfig>, IAsyncInitializable {
   public string Name => "AllDebrid";
   public bool IsReady { get; private set; } = false;
   public AllDebridConfig Config { get; set; } = new();

   private readonly ILogger<AllDebrid> _logger;
   private readonly IPluginService _pluginService;
   private readonly IHttpService _httpService;
   private AllDebridNETClient _client;
   private readonly AsyncRetryPolicy _retryPolicy;
   private Hosts _supportedHosts = new();

   public AllDebrid(ILogger<AllDebrid> logger, IPluginService pluginService, IHttpService httpService) {
      _logger = logger;
      _pluginService = pluginService;
      _httpService = httpService;
      _client = new AllDebridNETClient(Config.Agent, Config.ApiKey);
      // TODO à tester
      _retryPolicy = Policy.Handle<AllDebridException>(ex => ex.Message.Contains("REDIRECTOR_ERROR"))
         .WaitAndRetryAsync(10, _ => TimeSpan.FromSeconds(5));
   }

   public async Task InitializeAsync() {
      _pluginService.SaveConfig(this);
      _logger.LogInformation("Initializing AllDebrid plugin...");
      if (string.IsNullOrWhiteSpace(Config.ApiKey)) {
         _logger.LogWarning("AllDebrid plugin is not configured. Please provide an API key.");
         return;
      }
      _client = new AllDebridNETClient(Config.Agent, Config.ApiKey);
      User? user = await _client.User.GetAsync();
      if (user is null || !user.IsPremium) {
         _logger.LogWarning("Either the user was not found or you are not a premium user");
         return;
      }
      await UpdateHostCacheAsync();
   }

   public bool CanDebride(MediaLink link) {
      // Test if the link is correct
      // TODO : Déplacer la vérification du lien au serveur
      // Normalement on ne devrait pas arriver ici si le plugin n'est pas Ready
      if (!IsReady || string.IsNullOrEmpty(link.Url) || !Uri.TryCreate(link.Url, UriKind.Absolute, out Uri? uri)) return false;

      if (link.Protocol is LinkProtocol.Torrent) {
         return true;
      }
      return true;
   }

   public async Task<MediaBase> DebrideAsync(MediaBase media) {
      _logger.LogInformation("Starting debriding process for {Title}", media.Title);
      List<MediaLink> debridedLinks = [];

      // TODO: Implémenter la logique de batching pour les séries ici.
      if (media is SeriesMedia) {
         //...
      }

      foreach (MediaLink link in media.Links) {
         if (!CanDebride(link)) continue;

         string targetLink = link.Url;
         string? unlockedLink = null;
         
         // 1 - Detect if the link is protected

         // TODO
         if (true) {
            _logger.LogInformation("Unlocking protected link: {Url}", link.Url);
            // ICI : On veut faire la politique de retry, uniquement sur le redirectorAsync car c'est le seul qui peux causer des soucis
            List<string> redirectorResult = await _retryPolicy.ExecuteAsync(async () => {
               // TODO : Logger le nombre d'essaies
               return await _client.Links.RedirectorAsync(link.Url);
            });

            if (redirectorResult.Count > 1) {
               // ça veut dire que c'est un dossier, redirector est utilisé aussi pour les liens qui sont des dossiers de fichier
               // Pour l'instant les dossiers et torrents avec plusieurs fichiers ne sont pas supportés
               throw new InvalidOperationException("Protected link : Unsupported operation");
            }

            targetLink = redirectorResult.First();
            _logger.LogInformation("Redirected to: {Url}", targetLink);
         }

         if (link.Protocol is LinkProtocol.Torrent) {
            MagnetAddResult? magnetAddResult;
            if (link.TorrentType is TorrentLinkType.TorrentFile) {
               byte[] torrentFile = await _httpService.GetBytesAsync(link.Url);
               magnetAddResult = await _client.Magnet.UploadFileAsync(torrentFile);
            } else {
               magnetAddResult = await _client.Magnet.UploadMagnetAsync(link.Url);
            }
            // TODO : A tester
            if (magnetAddResult is null)
               throw new InvalidOperationException($"Failed to upload magnet or torrent");

            Magnet? magnet = await _client.Magnet.StatusAsync(magnetAddResult.Id.ToString()!);
            while (magnet is null || magnet.StatusCode < 4) { // 4 is ready and above is error
               magnet = await _client.Magnet.StatusAsync(magnetAddResult.Id.ToString()!);
               await Task.Delay(5000);
            }

            if (magnet.Files!.Count == 0)
               throw new InvalidOperationException("No files present in the torrent");

            var realFile = magnet.Files[0];

            DownloadLink downloadLink = await _client.Links.DownloadLinkAsync(realFile.DownloadLink!);
            unlockedLink = downloadLink.Link;
         }

         try {
            DownloadLink downloadLink = await _client.Links.DownloadLinkAsync(targetLink);
            if (downloadLink.Delayed is not null) {
               // TODO : Process delayed links
            }
            unlockedLink = downloadLink.Link;
         } catch (Exception ex) {
            _logger.LogError("Error occured : {Message}", ex.Message);
         }

         //try {
            
         //} catch (Exception ex) {
         //   _logger.LogError(ex, "Failed to debride mirror {Url} for {Title}. Trying next mirror.", link.Url, media.Title);
         //}

         if (unlockedLink != null) {
            link.Url = unlockedLink;
            debridedLinks.Add(link);
            _logger.LogInformation("Successfully debrided one mirror for {Title}. Stopping search.", media.Title);
            break; // Succès, on arrête de chercher.
         }
      }

      if (debridedLinks.Count == 0) {
         _logger.LogError("Failed to debride any link for {Title}", media.Title);
      }

      media.Links = debridedLinks;
      return media;
   }

   private async Task UpdateHostCacheAsync() {
      _logger.LogInformation("Updating supported host cache...");
      try {
         _supportedHosts = await _client.Hosts.GetHostsAsync();
         IsReady = true;
         _logger.LogInformation("Host cache updated with {Count} hosts.", _supportedHosts.HostList?.Count);
      } catch (Exception ex) {
         _logger.LogError(ex, "An unexpected error occurred while updating host cache.");
         IsReady = false;
      }
   }
}
