using MediaSphereCore.Enums;
using MediaSphereCore.Helpers;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;
using MediaSphereCore.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace WawacitySourcePlugin.Tests;

public class WawacityEbooksTests : IDisposable {
   private readonly RealHttpService _http = new();
   private readonly Wawacity _plugin;

   public WawacityEbooksTests() {
      _plugin = new Wawacity(
         NullLogger<Wawacity>.Instance,
         new FakePluginService(),
         _http,
         new NoOpVideoMediaInfoParserService()) {
         Config = new WawacityConfig {
            BaseUrl = "https://www.wawacity.dance/",
            EbookCategory = WawacityEbookCategory.Livres
         }
      };
   }

   public void Dispose() {
      _http.Dispose();
   }

   [Fact]
   public void ProcessResult_BookBlock_ShouldParseEbookMetadata() {
      const string html = """
         <html><body>
         <div class="wa-sub-block wa-post-detail-item">
            <div class="wa-sub-block-title">
               <a href="?p=ebook&id=96427-le-meilleur-est-venir-patricia-hespel-2025"><i class="flag flag-fr"></i> Le meilleur est à venir - Patricia Hespel (2025)<i> [Livres]</i> </a>
            </div>
            <div class="content row">
               <div class="cover col-md-2">
                  <a href="?p=ebook&id=96427-le-meilleur-est-venir-patricia-hespel-2025"><img src="/img/ebooks/fe56896f66793d9d6934432cb735a486.webp"></a>
               </div>
               <div class="col-md-10">
                  <p>Un recueil de nouvelles sur la technologie.</p>
                  <div class="row wa-post-detail-list">
                     <ul>
                        <li><span>Editeur:</span><b><a href="?p=ebooks&search=Academia">Academia</a></b></li>
                        <li><span>Nombre de pages:</span><b>99</b></li>
                     </ul>
                  </div>
               </div>
            </div>
         </div>
         </body></html>
         """;

      var doc = HtmlHelper.LoadDocument(html);
      var results = _plugin.ProcessResult(doc, MediaType.Book);

      BookMedia book = Assert.IsType<BookMedia>(Assert.Single(results));
      Assert.Equal("?p=ebook&id=96427-le-meilleur-est-venir-patricia-hespel-2025", book.SourceId);
      Assert.Equal("Le meilleur est à venir", book.Title);
      Assert.Equal("Patricia Hespel", book.Author);
      Assert.Equal(2025, book.Year);
      Assert.Equal("Academia", book.Publisher);
      Assert.Equal(99, book.Pages);
      Assert.Equal("French", book.Language);
      Assert.Equal("Un recueil de nouvelles sur la technologie.", book.Description);
      Assert.Equal("https://www.wawacity.dance/img/ebooks/fe56896f66793d9d6934432cb735a486.webp", book.Image);
   }

   [Fact]
   public async Task GetLatestsAsync_Live_Books_ShouldReturnBooks() {
      var results = (await _plugin.GetLatestsAsync(MediaType.Book)).ToList();

      Assert.NotEmpty(results);
      var books = results.OfType<BookMedia>().ToList();
      Assert.Equal(results.Count, books.Count);
      Assert.All(books, b => {
         Assert.False(string.IsNullOrWhiteSpace(b.Title));
         Assert.StartsWith("?p=ebook&id=", b.SourceId, StringComparison.OrdinalIgnoreCase);
         Assert.False(string.IsNullOrWhiteSpace(b.Image));
      });
   }

   [Fact]
   public async Task SearchAsync_Live_Books_ShouldReturnMatchingBooks() {
      var results = (await _plugin.SearchAsync("dune", MediaType.Book, limit: 15)).OfType<BookMedia>().ToList();

      Assert.NotEmpty(results);
      Assert.All(results, b => {
         Assert.False(string.IsNullOrWhiteSpace(b.Title));
         Assert.StartsWith("?p=ebook&id=", b.SourceId, StringComparison.OrdinalIgnoreCase);
      });
   }

   [Fact]
   public async Task GetMediaDetailsAsync_Live_Book_ShouldReturnSynopsisSizeAndHosterLinks() {
      var latests = (await _plugin.GetLatestsAsync(MediaType.Book)).OfType<BookMedia>().ToList();
      Assert.NotEmpty(latests);

      BookMedia candidate = latests[0];
      MediaBase detailed = await _plugin.GetMediaDetailsAsync(candidate);

      BookMedia detailedBook = Assert.IsType<BookMedia>(detailed);
      Assert.False(string.IsNullOrWhiteSpace(detailedBook.Description));
      Assert.NotEmpty(detailedBook.Links);
      Assert.All(detailedBook.Links, link => {
         Assert.True(link.IsDirect);
         Assert.Equal(DirectLinkType.Hoster, link.DirectType);
         Assert.False(string.IsNullOrWhiteSpace(link.Url));
      });
   }

   private sealed class NoOpVideoMediaInfoParserService : IVideoMediaInfoParserService {
      public VideoMediaInfo ParseMediaTitle(string rawTitle, MediaType mediaType) =>
         new() { Title = rawTitle };
   }
}
