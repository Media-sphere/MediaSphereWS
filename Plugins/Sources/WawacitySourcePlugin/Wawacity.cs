using HtmlAgilityPack;
using MediaSphereCore.Enums;
using MediaSphereCore.Helpers;
using MediaSphereCore.Media;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using Microsoft.Extensions.Logging;
using WawacitySourcePlugin.Handlers;

namespace WawacitySourcePlugin;

public class Wawacity : PluginBase, ISourcePlugin, IAsyncInitializable, IConfigurablePlugin<WawacityConfig> {
   private readonly ILogger<Wawacity> _logger;
   private readonly IPluginService _pluginService;
   private readonly IHttpService _http;
   private readonly IReadOnlyList<IWawacityMediaHandler> _handlers;

   public WawacityConfig Config { get; set; } = new WawacityConfig();

   public Wawacity(
      ILogger<Wawacity> logger,
      IPluginService pluginService,
      IHttpService http,
      IVideoMediaInfoParserService mediaInfoParserService) {
      _logger = logger;
      _pluginService = pluginService;
      _http = http;
      _handlers = [
         new WawacityMovieHandler(mediaInfoParserService),
         new WawacitySeriesHandler(mediaInfoParserService),
         new WawacityBookHandler(() => Config)
      ];
   }

   public bool CanGetLatests(MediaType mediaType) => _handlers.Any(h => h.CanHandle(mediaType));
   public bool CanSearch(MediaType mediaType) => _handlers.Any(h => h.CanHandle(mediaType));

   public IEnumerable<MediaType> GetSupportedMediaTypes() {
      yield return MediaType.Movie;
      yield return MediaType.Series;
      yield return MediaType.Anime;
      yield return MediaType.Book;
   }

   public Task InitializeAsync() {
      if (string.IsNullOrWhiteSpace(Config.BaseUrl)) {
         _logger.LogWarning("Wawacity plugin is not configured. Please provide a valid domain.");
         return Task.CompletedTask;
      }

      _pluginService.ScheduleRecurring(this, "DomainCheck", TimeSpan.FromHours(6), async ct => {
         await CheckDomainAsync(ct);
         _pluginService.SaveConfig(this);
      });
      return Task.CompletedTask;
   }

   private async Task CheckDomainAsync(CancellationToken ct) {
      try {
         // Use a fresh HttpClient to bypass potential DNS caching in the shared service
         using HttpClient client = new HttpClient(new SocketsHttpHandler {
            PooledConnectionLifetime = TimeSpan.Zero // Force new connection
         }) {
            Timeout = TimeSpan.FromSeconds(30)
         };
         // Set User Agent as Wawacity blocks default/empty agents
         client.DefaultRequestHeaders.Add("User-Agent", _http.UserAgent);

         HttpResponseMessage response = await client.GetAsync(new Uri(Config.BaseUrl), ct);
         if (response.IsSuccessStatusCode) {
            string currentUrl = response.RequestMessage!.RequestUri!.ToString();
            // Normalize trailing slash
            if (!currentUrl.EndsWith('/')) currentUrl += '/';
            if (Config.BaseUrl != currentUrl) {
               _logger.LogInformation("Wawacity domain changed to : {domain}", currentUrl);
               Config.BaseUrl = currentUrl;
            }
            IsReady = true;
         } else {
            _logger.LogWarning("Wawacity check failed with status code: {StatusCode}", response.StatusCode);
            IsReady = false;
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "Unable to check Wawacity domain");
         IsReady = false;
      }
   }

   public async Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null) {
      IWawacityMediaHandler? handler = GetHandler(type);
      if (handler is null) return [];

      string url = handler.BuildLatestsUrl(Config.BaseUrl, type, subcatorie);
      string html = await _http.GetStringAsync(url);
      return ProcessResult(HtmlHelper.LoadDocument(html), type);
   }

   public async Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20) {
      IWawacityMediaHandler? handler = GetHandler(type);
      if (handler is null || string.IsNullOrWhiteSpace(query)) return [];

      List<MediaBase> allResults = [];
      int effectiveLimit = limit == 20 ? 120 : limit;
      int totalPages = 1;

      for (int page = 1; page <= totalPages && allResults.Count < effectiveLimit; page++) {
         string url = handler.BuildSearchUrl(Config.BaseUrl, query, type, page);
         try {
            string html = await _http.GetStringAsync(url);
            HtmlDocument doc = HtmlHelper.LoadDocument(html);
            List<MediaBase> pageResults = ProcessResult(doc, type, effectiveLimit - allResults.Count);

            if (pageResults.Count == 0) break;
            if (page == 1) totalPages = WawacityHtmlHelper.GetTotalPages(doc);

            allResults.AddRange(pageResults);
         } catch (Exception ex) {
            _logger.LogError(ex, "Error searching Wawacity page {page} for {query}", page, query);
            break;
         }
      }
      return allResults;
   }

   public async Task<MediaBase> GetMediaDetailsAsync(MediaBase media) {
      IWawacityMediaHandler? handler = GetHandler(media.Type);
      if (handler is null) return media;

      string trimmedSourceId = media.SourceId.TrimStart('/');
      string url = $"{Config.BaseUrl.TrimEnd('/')}/{trimmedSourceId}";
      try {
         string html = await _http.GetStringAsync(url);
         HtmlDocument doc = HtmlHelper.LoadDocument(html);
         handler.EnrichDetails(doc, media, Config.BaseUrl);
         return media;
      } catch (Exception ex) {
         _logger.LogError(ex, "Error fetching details for {SourceId}", media.SourceId);
         return media;
      }
   }

   internal List<MediaBase> ProcessResult(HtmlDocument doc, MediaType mediaType, int limit = 20) {
      IWawacityMediaHandler? handler = GetHandler(mediaType);
      HtmlNodeCollection? blocks = WawacityHtmlHelper.GetBlocks(doc);
      if (handler is null || blocks is null) return [];

      List<MediaBase> results = [];
      foreach (HtmlNode block in blocks.Take(limit)) {
         MediaBase? media = handler.ParseListBlock(block, mediaType, Config.BaseUrl, Name);
         if (media is not null) {
            results.Add(media);
         }
      }
      return results;
   }

   private IWawacityMediaHandler? GetHandler(MediaType type) =>
      _handlers.FirstOrDefault(h => h.CanHandle(type));
}
