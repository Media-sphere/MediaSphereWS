using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Interfaces.Parsers;
using MediaSphereWS.Parsers.UserAgent;

namespace MediaSphereWS.Infrastructure.Workers;

[RegisterHostedService]
public class UserAgentWorker(
    ILogger<UserAgentWorker> logger,
    ISettingsService settingsService) : BackgroundService {
   private readonly ILogger<UserAgentWorker> _logger = logger;
   private readonly ISettingsService _settingsService = settingsService;
   private static readonly List<IUserAgentParser> Parsers = [
       new JsonUserAgentParser(),
       new PlainTextUserAgentParser()
   ];

   protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
      try {
         while (!stoppingToken.IsCancellationRequested) {
            string url = _settingsService.Settings.UserAgentUpdateUrl;
            if (string.IsNullOrWhiteSpace(url)) {
               await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
               continue;
            }

            _logger.LogInformation("Checking for User Agent updates from {Url}", url);
            try {
               string latestAgent = await FetchLatestUserAgentAsync(url, stoppingToken);

               if (_settingsService.Settings.UserAgent != latestAgent) {
                  _logger.LogInformation("New User Agent detected: {UserAgent}", latestAgent);
                  _settingsService.Settings.UserAgent = latestAgent;
                  _settingsService.SaveSettings();
               }
            } catch (Exception ex) {
               _logger.LogError(ex, "Failed to update User Agent automatically");
            }

            // Mise à jour une fois par jour
            await Task.Delay(TimeSpan.FromDays(1), stoppingToken);
         }
      } catch (OperationCanceledException) {
         _logger.LogInformation("{Service} shutdown", nameof(UserAgentWorker));
      }

   }

   public static async Task<string> FetchLatestUserAgentAsync(string url, CancellationToken ct = default) {
      using HttpClient client = new HttpClient {
         Timeout = TimeSpan.FromSeconds(15)
      };
      HttpResponseMessage response = await client.GetAsync(url, ct);
      response.EnsureSuccessStatusCode();

      string contentType = response.Content.Headers.ContentType?.MediaType ?? "text/plain";
      string content = await response.Content.ReadAsStringAsync(ct);

      if (string.IsNullOrWhiteSpace(content)) {
         throw new InvalidOperationException("The update URL returned empty content.");
      }

      IUserAgentParser? parser = Parsers.FirstOrDefault(p => p.CanParse(contentType, content));
      return parser is null ?
         throw new NotSupportedException("No suitable parser found for the content type.") :
         parser.Parse(content);
   }
}
