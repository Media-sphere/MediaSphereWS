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

public class AllDebrid : PluginBase, IDebriderPlugin, IConfigurablePlugin<AllDebridConfig>, IAsyncInitializable {
   public AllDebridConfig Config { get; set; } = new AllDebridConfig();
   private readonly ILogger<AllDebrid> _logger;
   private readonly IHttpService _httpService;
   private readonly IPluginService _pluginService;
   private AllDebridNETClient _client;
   private readonly AsyncRetryPolicy _retryPolicy;
   private Hosts _supportedHosts = new();

   public AllDebrid(ILogger<AllDebrid> logger, IHttpService httpService, IPluginService pluginService) {
      _logger = logger;
      _httpService = httpService;
      _pluginService = pluginService;
      _client = new AllDebridNETClient(Config.Agent, Config.ApiKey);
      _retryPolicy = Policy.Handle<AllDebridException>(ex => ex.ErrorCode.Equals("REDIRECTOR_ERROR"))
         .WaitAndRetryAsync(retryCount: 10, _ => TimeSpan.FromSeconds(5), onRetry: (exception, timeSpan, retryCount, context) => {
            //_logger.LogWarning("Retry {RetryCount}", retryCount);
         });
   }

   public async Task InitializeAsync() {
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

      // Schedule periodic magnet / torrent cleanup
      _pluginService.ScheduleRecurring(this, "MagnetCleanup", TimeSpan.FromHours(12), CleanupOldMagnetsAsync);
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

      // Un lien direct brut (Raw) n'a pas besoin de débrideur
      if (link.IsDirect && link.DirectType == DirectLinkType.Raw) {
         return false;
      }

      // Support de tout type de torrent
      if (link.IsTorrent) {
         return true;
      }

      string inputHost = linkUri.Host;
      IEnumerable<Host> allHosts = _supportedHosts.HostList!.Values.Concat(_supportedHosts.Redirectors!.Values);

      return IsHostInList(inputHost, allHosts);
   }

   public async Task<MediaBase> DebrideAsync(MediaBase media, CancellationToken ct = default) {
      _logger.LogInformation("Starting debriding process for {Title}", media.Title);

      // Support des séries et animés complets
      if (media is SeriesMedia series) {
         foreach (var season in series.Seasons) {
            foreach (var ep in season.Episodes) {
               if (ct.IsCancellationRequested) break;
               ep.Links = await DebrideLinksAsync(ep.Links, $"{series.Title} S{season.Number:D2}E{ep.EpisodeNumber:D2}", ct);
            }
         }
         return series;
      }

      // Logique de base pour les media uniques
      string displayTitle = media is EpisodeMedia singleEp
         ? $"{singleEp.Title} S{singleEp.SeasonNumber:D2}E{singleEp.EpisodeNumber:D2}"
         : media.Title;
      media.Links = await DebrideLinksAsync(media.Links, displayTitle, ct);
      return media;
   }

   private async Task<List<MediaLink>> DebrideLinksAsync(IEnumerable<MediaLink> links, string title, CancellationToken ct) {
      List<MediaLink> debridedLinks = [];

      foreach (MediaLink link in links) {
         if (ct.IsCancellationRequested) break;
         if (!CanDebride(link)) continue;

         try {
            string? unlockedLink = await DebrideSingleLinkAsync(link, ct);
            if (unlockedLink is not null) {
               link.Url = unlockedLink;
               debridedLinks.Add(link);
               _logger.LogInformation("Successfully debrided one mirror for {Title}. Stopping search.", title);
               break; // Succès, on arrête de chercher.
            } else {
               _logger.LogWarning("Failed to debride mirror {Url} for {Title}. Trying next mirror.", link.Url, title);
            }
         } catch (Exception ex) {
            _logger.LogError(ex, "Error debriding mirror {Url} for {Title}", link.Url, title);
         }
      }

      if (debridedLinks.Count == 0 && !ct.IsCancellationRequested) {
         _logger.LogError("Failed to debride any link for {Title}. All links seems to be dead", title);
      }

      return debridedLinks;
   }

   private async Task<string?> DebrideSingleLinkAsync(MediaLink link, CancellationToken ct) {
      string targetLink = link.Url;
      string? unlockedLink = null;

      // 1 - On gère les torrents
      if (link.Protocol is LinkProtocol.Torrent) {
         return await DebrideTorrentAsync(link, ct);
      }

      // 2 - Detect if the link is protected
      if (IsLinkProtected(link)) {
         _logger.LogInformation("Unlocking protected link: {Url}", link.Url);
         // ICI : On veut faire la politique de retry, uniquement sur le redirectorAsync car c'est le seul qui peux causer des soucis
         List<string> redirectorResult = await _retryPolicy.ExecuteAsync(async () => {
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

      return unlockedLink;
   }

   private async Task<string?> DebrideTorrentAsync(MediaLink link, CancellationToken ct) {
      MagnetAddResult? magnetAddResult;
      if (link.TorrentType is TorrentLinkType.TorrentFile) {
         byte[] torrentFile = await _httpService.GetBytesAsync(link.Url);
         magnetAddResult = await UploadWithFallbackAsync(async () => await _client.Magnet.UploadFileAsync(torrentFile, ct), ct);
      } else {
         magnetAddResult = await UploadWithFallbackAsync(async () => await _client.Magnet.UploadMagnetAsync(link.Url, ct), ct);
      }

      // TODO : A tester
      if (magnetAddResult is null)
         throw new InvalidOperationException($"Failed to upload magnet or torrent");

      Magnet? magnet = await _client.Magnet.StatusAsync(magnetAddResult.Id.ToString()!);
      while (!ct.IsCancellationRequested && (magnet is null || magnet.StatusCode < 4)) { // 4 is ready and above is error
         magnet = await _client.Magnet.StatusAsync(magnetAddResult.Id.ToString()!);
         await Task.Delay(5000, ct);
      }

      if (ct.IsCancellationRequested || magnet == null) return null;

      if (magnet!.Files!.Count == 0)
         throw new InvalidOperationException("No files present in the torrent");

      // On récupère le premier fichier pour l'instant
      // TODO : Support torrent with multiple files
      // TODO : Intelligent search files using extensions (.mkv)
      if (magnet.Files.Count > 1) {
         // Temporary logic until support for multiple files is improved
         DownloadLink dl = await _client.Links.DownloadLinkAsync(magnet.Files[0].DownloadLink!);
         return dl.Link;
      } else {
         DownloadLink downloadLink = await _client.Links.DownloadLinkAsync(magnet.Files[0].DownloadLink!);
         return downloadLink.Link;
      }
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

   private async Task<MagnetAddResult?> UploadWithFallbackAsync(Func<Task<MagnetAddResult?>> uploadFunc, CancellationToken ct) {
      try {
         return await uploadFunc();
      } catch (Exception ex) {
         _logger.LogWarning(ex, "Failed to upload torrent/magnet to AllDebrid. Running emergency cleanup in case account limit was reached...");
         await CleanupOldMagnetsAsync(ct);
         return await uploadFunc();
      }
   }

   private async Task CleanupOldMagnetsAsync(CancellationToken ct = default) {
      if (string.IsNullOrWhiteSpace(Config.ApiKey)) return;

      try {
         _logger.LogInformation("Checking AllDebrid magnets count for cleanup (limit: {Threshold})...", Config.MaxMagnetCount);
         List<Magnet> allMagnets = await _client.Magnet.StatusAllAsync(status: null, ct);
         if (allMagnets == null || allMagnets.Count <= Config.MaxMagnetCount) {
            _logger.LogInformation("AllDebrid magnet count is {Count}/{Threshold}. No cleanup needed.", allMagnets?.Count ?? 0, Config.MaxMagnetCount);
            return;
         }

         int excessCount = allMagnets.Count - Config.MaxMagnetCount;
         _logger.LogInformation("AllDebrid magnet count ({Count}) exceeds threshold ({Threshold}). Purging {Excess} oldest completed/error magnets...", allMagnets.Count, Config.MaxMagnetCount, excessCount);

         // On ne supprime que les torrents terminés ou en erreur (StatusCode >= 4)
         // StatusCode < 4 correspond aux torrents en cours (in queue, downloading, compressing, uploading)
         var candidates = allMagnets
            .Where(m => m.StatusCode.HasValue && m.StatusCode.Value >= 4)
            .OrderBy(m => m.UploadDate ?? 0)
            .ThenBy(m => m.Id)
            .Take(excessCount)
            .ToList();

         if (candidates.Count == 0) {
            _logger.LogWarning("Cannot cleanup magnets: no completed or failed magnets available for deletion.");
            return;
         }

         int deletedCount = 0;
         foreach (var magnet in candidates) {
            if (ct.IsCancellationRequested) break;
            try {
               await _client.Magnet.DeleteAsync(magnet.Id.ToString(), ct);
               deletedCount++;
               await Task.Delay(100, ct); // Rate limit protection
            } catch (Exception ex) {
               _logger.LogWarning(ex, "Failed to delete magnet {Id} ({Filename})", magnet.Id, magnet.Filename);
            }
         }

         _logger.LogInformation("Successfully deleted {DeletedCount} old magnets from AllDebrid.", deletedCount);
      } catch (OperationCanceledException) {
         _logger.LogInformation("AllDebrid magnet cleanup was cancelled.");
      } catch (Exception ex) {
         _logger.LogError(ex, "An error occurred during AllDebrid magnet cleanup.");
      }
   }
}
