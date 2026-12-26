using MediaSphereCore.Enums;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;
using MediaSphereCore.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Torrent9SourcePlugin.Tests;

public class Torrent9PluginTests : IDisposable {
   private readonly RealHttpService _http = new();
   private readonly Torrent9 _plugin;

   public Torrent9PluginTests() {
      _plugin = new Torrent9(
         NullLogger<Torrent9>.Instance,
         new FakePluginService(),
         _http,
         new NoOpVideoMediaInfoParserService()) {
         Config = new Torrent9Config {
            BaseUrl = "https://torrent9.rocks"
         }
      };
   }

   public void Dispose() {
      _http.Dispose();
      GC.SuppressFinalize(this);
   }

   [Fact]
   public async Task InitializeAsync_WithBaseUrl_ShouldNormalizeAndSetReady() {
      var plugin = new Torrent9(NullLogger<Torrent9>.Instance, new FakePluginService(), _http, new NoOpVideoMediaInfoParserService()) {
         Config = new Torrent9Config { BaseUrl = "https://torrent9.rocks/" }
      };

      await plugin.InitializeAsync();

      Assert.True(plugin.IsReady);
      Assert.Equal("https://torrent9.rocks", plugin.Config.BaseUrl);
   }

   [Fact]
   public void ParseListPage_WithLeadingScriptAndNoTbody_ShouldParseMatchingCategoryRows() {
      const string html = """
         <script>window['ad'] = 'fake';</script>
         <!DOCTYPE html>
         <html><body>
         <table class="table table-striped table-bordered cust-table -table">
           <thead><tr><th>Nom</th><th>Taille</th><th>Seed</th><th>Leech</th></tr></thead>
           <tr>
             <td><i class="Films"></i> <a href="/detail/83629">Matrix.Revolutions.2003.MULTI.VFI.2160p.BluRay</a></td>
             <td>5.84 GB</td>
             <td>14</td>
             <td>0</td>
           </tr>
           <tr>
             <td><i class="Séries"></i> <a href="/detail/89844">12.12.12.2026.S01.MULTi.VFF.1080p.WEB</a></td>
             <td>37.93 GB</td>
             <td>45</td>
             <td>279</td>
           </tr>
           <tr>
             <td><i class="Ebooks"></i> <a href="/detail/89703">Liberation.21.Decembre.2026.FR.[PDF]-Kalyst</a></td>
             <td>20.33 MB</td>
             <td>34</td>
             <td>0</td>
           </tr>
         </table>
         </body></html>
         """;

      List<MediaBase> movies = _plugin.ParseListPage(html, MediaType.Movie);
      Assert.Single(movies);
      Assert.IsType<MovieMedia>(movies[0]);
      Assert.Equal("83629", movies[0].SourceId);
      Assert.Equal("5.84 GB", movies[0].Size);

      List<MediaBase> series = _plugin.ParseListPage(html, MediaType.Series);
      Assert.Single(series);
      Assert.IsType<EpisodeMedia>(series[0]);
      Assert.Equal("89844", series[0].SourceId);
      Assert.Equal(MediaType.Series, ((EpisodeMedia)series[0]).ParentType);

      List<MediaBase> books = _plugin.ParseListPage(html, MediaType.Book);
      Assert.Empty(books);
   }

   [Fact]
   public void ApplyDetailPage_ShouldExtractImageDescriptionSizeAndTorrentLinks() {
      const string html = """
         <script>window['ad'] = 'fake';</script>
         <!DOCTYPE html>
         <html><body>
         <div class="movie-detail">
           <div class="movie-img"><img src="https://zimage.cc/uploads/screen/abc.webp" /></div>
           <div class="movie-information">
             <ul><li><strong>Poids du torrent</strong></li><li>:</li><li>2.43 GB</li></ul>
             <p><strong>Sonic 3</strong></p>
             <p>Sonic, Knuckles et Tails affrontent Shadow.</p>
           </div>
           <a href="/get_torrents/abc123">Télécharger le Torrent</a>
           <a href="magnet:?xt=urn:btih:abc123&amp;tr=udp://tracker.example:1337">Magnet Link</a>
         </div>
         </body></html>
         """;

      var movie = new MovieMedia { SourceId = "68841", SourceName = "Torrent9", Title = "Sonic 3" };
      Torrent9.ApplyDetailPage(movie, html, "https://torrent9.rocks");

      Assert.Equal("https://zimage.cc/uploads/screen/abc.webp", movie.Image);
      Assert.Equal("Sonic, Knuckles et Tails affrontent Shadow.", movie.Description);
      Assert.Equal("2.43 GB", movie.Size);
      Assert.Equal(2, movie.Links.Count);
      Assert.Contains(movie.Links, l => l.TorrentType == TorrentLinkType.Magnet && l.Url.StartsWith("magnet:?xt=urn:btih:abc123"));
      Assert.Contains(movie.Links, l => l.TorrentType == TorrentLinkType.TorrentFile && l.Url == "https://torrent9.rocks/get_torrents/abc123");
   }

   [Fact]
   [Trait("Category", "Integration")]
   public async Task Live_GetLatestsAndDetails_ShouldReturnMoviesWithTorrentLinks() {
      await _plugin.InitializeAsync();
      List<MediaBase> movies = (await _plugin.GetLatestsAsync(MediaType.Movie)).ToList();

      Assert.NotEmpty(movies);
      MediaBase detailed = await _plugin.GetMediaDetailsAsync(movies[0]);
      Assert.NotEmpty(detailed.Links);
      Assert.Contains(detailed.Links, l => l.Protocol == LinkProtocol.Torrent);
   }

   [Fact]
   [Trait("Category", "Integration")]
   public async Task Live_SearchMovies_ShouldReturnResults() {
      await _plugin.InitializeAsync();
      List<MediaBase> results = (await _plugin.SearchAsync("matrix", MediaType.Movie, limit: 10)).ToList();

      Assert.NotEmpty(results);
   }

   private sealed class NoOpVideoMediaInfoParserService : IVideoMediaInfoParserService {
      public VideoMediaInfo ParseMediaTitle(string rawTitle, MediaType mediaType) =>
         new() { Title = rawTitle, AudioLanguages = [], Subtitles = [] };
   }
}
