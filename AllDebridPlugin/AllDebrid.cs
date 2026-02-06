using System.Reflection;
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
   public string? Description => GetType().Assembly.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description;
   public string Version => GetType().Assembly.GetName().Version?.ToString() ?? "1.0.0";
   public bool IsReady { get; private set; } = false;
   public AllDebridConfig Config { get; set; } = new AllDebridConfig();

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
      _retryPolicy = Policy.Handle<AllDebridException>(ex => ex.ErrorCode.Equals("REDIRECTOR_ERROR"))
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
      // Test si le lien est correct
      // TODO : Déplacer la vérification du lien au serveur
      // Normalement on ne devrait pas arriver ici si le plugin n'est pas Ready
      if (!IsReady || string.IsNullOrEmpty(link.Url) || !Uri.TryCreate(link.Url, UriKind.Absolute, out Uri? linkUri)) {
         if (!string.IsNullOrEmpty(link.Url)) {
            _logger.LogWarning("The link seems to be broken, ignoring: {Url}", link.Url);
         }
         return false;
      }

      // Support de tout type de torrent
      if (link.Protocol is LinkProtocol.Torrent) {
         return true;
      }

      string inputHost = linkUri.Host;
      IEnumerable<Host> allHosts = _supportedHosts.HostList!.Values.Concat(_supportedHosts.Redirectors!.Values);

      return IsHostInList(inputHost, allHosts);
   }

   public async Task<MediaBase> DebrideAsync(MediaBase media) {
      _logger.LogInformation("Starting debriding process for {Title}", media.Title);
      List<MediaLink> debridedLinks = [];

      // TODO: Implémenter la logique pour les séries ici.
      if (media is SeriesMedia) {
         //...
      }

      // Logique de base pour les media uniques
      foreach (MediaLink link in media.Links) {
         if (!CanDebride(link)) continue;

         string targetLink = link.Url;
         string? unlockedLink = null;

         // 1 - On gère les torrents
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

            // On récupère le premier fichier pour l'instant
            // TODO : Support torrent with multiple files
            // TODO : Intelligent search files using extensions (.mkv)
            if (magnet.Files.Count > 1) {
               magnet.Files.ForEach(async file => {
                  DownloadLink downloadLink = await _client.Links.DownloadLinkAsync(file.DownloadLink!);
                  //debridedLinks.Add(downloadLink.Link);
               });
            } else {
               DownloadLink downloadLink = await _client.Links.DownloadLinkAsync(magnet.Files[0].DownloadLink!);
               unlockedLink = downloadLink.Link;
            }
         }

         // 2 - Detect if the link is protected

         if (IsLinkProtected(link)) {
            _logger.LogInformation("Unlocking protected link: {Url}", link.Url);
            // ICI : On veut faire la politique de retry, uniquement sur le redirectorAsync car c'est le seul qui peux causer des soucis
            List<string> redirectorResult = await _retryPolicy.ExecuteAsync(async () => {
               // TODO : Logger le nombre d'essaies
               return await _client.Links.RedirectorAsync(link.Url);
            });

            if (redirectorResult.Count > 1) {
               // ça veut dire que c'est un dossier, redirector est utilisé aussi pour les liens qui sont des dossiers de fichier
               // Pour l'instant les dossiers et torrents avec plusieurs fichiers ne sont pas supportés
               // TODO : Support folders
               throw new InvalidOperationException("Protected link : Unsupported operation");
            }

            targetLink = redirectorResult.First();
            _logger.LogInformation("Redirected to: {Url}", targetLink);
         }

         // 3 - On debride le fichier potentiel
         if (unlockedLink is null) {
            try {
               DownloadLink downloadLink = await _client.Links.DownloadLinkAsync(targetLink);
               if (downloadLink.Delayed is not null) {
                  // TODO : Process delayed links
               }
               unlockedLink = downloadLink.Link;
            } catch (Exception ex) {
               _logger.LogError("Error occured : {Message}", ex.Message);
            }
         }

         // TODO : Add a way to tell MediaSphere to switch to another miror
         //try {

         //} catch (Exception ex) {
         //   _logger.LogError(ex, "Failed to debride mirror {Url} for {Title}. Trying next mirror.", link.Url, media.Title);
         //}

         if (unlockedLink is not null) {
            link.Url = unlockedLink;
            debridedLinks.Add(link);
            _logger.LogInformation("Successfully debrided one mirror for {Title}. Stopping search.", media.Title);
            break; // Succès, on arrête de chercher.
         } else {
            _logger.LogWarning("Failed to debride mirror {Url} for {Title}. Trying next mirror.", link.Url, media.Title);
         }
      }

      if (debridedLinks.Count == 0) {
         _logger.LogError("Failed to debride any link for {Title}. All links seems to be dead", media.Title);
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

   private bool IsLinkProtected(MediaLink link) {
      // On s'assure d'avoir un Uri valide pour extraire l'hôte
      if (string.IsNullOrEmpty(link.Url) || !Uri.TryCreate(link.Url, UriKind.Absolute, out Uri? linkUri)) {
         return false; // Ne peut pas être protégé s'il n'est pas valide
      }
      string inputHost = linkUri.Host;
      // Appel du helper avec UNIQUEMENT la liste des redirectors
      return IsHostInList(inputHost, _supportedHosts.Redirectors!.Values);
   }

   /// <summary>
   /// Vérifie si un nom d'hôte (ex: "www.domain.com") est présent
   /// dans une liste d'objets Host fournie.
   /// </summary>
   /// <param name="inputHost">Le nom d'hôte à tester.</param>
   /// <param name="hostsToSearch">La liste des hôtes (ex: Redirectors ou HostList) à parcourir.</param>
   /// <returns>True si une correspondance est trouvée, sinon false.</returns>
   private static bool IsHostInList(string inputHost, IEnumerable<Host> hostsToSearch) {
      // === EXCEPTION HARDCODÉE ===
      if (inputHost.Contains("dl-protect", StringComparison.OrdinalIgnoreCase)) {
         return true;
      }
      // ===========================
      foreach (Host host in hostsToSearch) {
         if (host.Domains == null) continue;

         foreach (var supportedDomain in host.Domains) {
            if (string.IsNullOrEmpty(supportedDomain)) continue;

            // On vérifie si l'hôte de l'URL se termine par le domaine supporté
            // (pour gérer les sous-domaines, ex: "www.domain.com" match "domain.com")
            if (inputHost.EndsWith(supportedDomain, StringComparison.OrdinalIgnoreCase)) {
               return true;
            }
         }
      }

      // Non trouvé dans la liste fournie
      return false;
   }
}
