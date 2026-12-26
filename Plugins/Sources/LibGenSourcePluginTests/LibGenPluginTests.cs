using MediaSphereCore.Enums;
using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace LibGenSourcePlugin.Tests;

public class LibGenPluginTests : IDisposable {
   private readonly RealHttpService _http = new();
   private readonly LibGen _plugin;

   public LibGenPluginTests() {
      _plugin = new LibGen(NullLogger<LibGen>.Instance, _http);
   }

   public void Dispose() {
      _http.Dispose();
   }

   [Fact]
   public void Capabilities_ShouldOnlySupportBooks() {
      Assert.True(_plugin.IsReady);
      Assert.Equal([MediaType.Book], _plugin.GetSupportedMediaTypes().ToList());
      Assert.True(_plugin.CanSearch(MediaType.Book));
      Assert.True(_plugin.CanGetLatests(MediaType.Book));
      Assert.False(_plugin.CanSearch(MediaType.Movie));
      Assert.False(_plugin.CanGetLatests(MediaType.Series));
   }

   [Fact]
   public void ParseSearchTable_ShouldExtractBookMetadata() {
      const string html = """
         <html><body>
         <table id="tablelibgen">
           <tbody>
             <tr>
               <td><a href="edition.php?id=143673667"><img src="/fictioncovers/4572000/e7c75dc2964ce80c19cb69140aae8614_small.jpg"></a></td>
               <td><b>Le cycle de Dune 1</b><br><a href="edition.php?id=143673667">Dune 1 <i></i></a><br><i><font color="green"> 2266155482; 9782266155489</font></i></td>
               <td>Frank Herbert</td>
               <td>Presses Pocket</td>
               <td><nobr>2005</nobr></td>
               <td>French</td>
               <td>720</td>
               <td><nobr><a href="/file.php?id=99923650">781 kB</a></nobr></td>
               <td>epub</td>
               <td><a href="/ads.php?md5=e7c75dc2964ce80c19cb69140aae8614">1</a></td>
             </tr>
           </tbody>
         </table>
         </body></html>
         """;

      List<BookMedia> books = _plugin.ParseSearchTable(html, "https://libgen.li/", limit: 10);

      BookMedia book = Assert.Single(books);
      Assert.Equal("e7c75dc2964ce80c19cb69140aae8614", book.SourceId);
      Assert.Equal("Dune 1", book.Title);
      Assert.Equal("Le cycle de Dune 1", book.Series);
      Assert.Equal("Frank Herbert", book.Author);
      Assert.Equal("Presses Pocket", book.Publisher);
      Assert.Equal(2005, book.Year);
      Assert.Equal("French", book.Language);
      Assert.Equal(720, book.Pages);
      Assert.Equal("781 kB", book.Size);
      Assert.Equal(BookFormat.EPUB, book.Format);
      Assert.Equal("epub", book.RawFormat);
      Assert.Equal("9782266155489", book.Isbn);
      Assert.Equal("https://libgen.li/fictioncovers/4572000/e7c75dc2964ce80c19cb69140aae8614.jpg", book.Image);
      Assert.Equal("143673667", book.Metadata["EditionId"]);
      Assert.Equal("e7c75dc2964ce80c19cb69140aae8614", book.Metadata["Md5"]);
   }

   [Fact]
   public void ApplyEditionJson_ShouldEnrichMissingFields() {
      var book = new BookMedia {
         SourceId = "e7c75dc2964ce80c19cb69140aae8614",
         Title = "Dune 1"
      };

      const string json = """
         {
           "143673667": {
             "title": "Dune 1",
             "series_name": "Le cycle de Dune",
             "author": "Frank Herbert",
             "publisher": "Presses Pocket",
             "edition": "Pocket SF",
             "year": "2005",
             "pages": "720",
             "add": {
               "1": { "key": "101", "value": "fre" },
               "2": { "key": "505", "value": "9782266155489" },
               "3": { "key": "996", "value": "<p>Un classique de la <b>science-fiction</b>.</p>" }
             }
           }
         }
         """;

      LibGen.ApplyEditionJson(book, json, "143673667");

      Assert.Equal("Le cycle de Dune", book.Series);
      Assert.Equal("Frank Herbert", book.Author);
      Assert.Equal("Presses Pocket", book.Publisher);
      Assert.Equal("Pocket SF", book.Edition);
      Assert.Equal(2005, book.Year);
      Assert.Equal(720, book.Pages);
      Assert.Equal("French", book.Language);
      Assert.Equal("9782266155489", book.Isbn);
      Assert.Equal("Un classique de la science-fiction.", book.Description);
   }

   [Fact]
   public void ApplyAdsPage_ShouldExtractDirectDownloadLink() {
      var book = new BookMedia {
         SourceId = "e7c75dc2964ce80c19cb69140aae8614",
         Title = "Dune 1"
      };

      const string adsHtml = """
         <html><body>
           <a href="get.php?md5=e7c75dc2964ce80c19cb69140aae8614&amp;key=TESTKEY123"><h2>GET</h2></a>
         </body></html>
         """;

      LibGen.ApplyAdsPage(book, adsHtml, "https://libgen.li/");

      MediaLink link = Assert.Single(book.Links);
      Assert.True(link.IsDirect);
      Assert.Equal(LinkProtocol.Direct, link.Protocol);
      Assert.Equal(DirectLinkType.Raw, link.DirectType);
      Assert.Equal("https://libgen.li/get.php?md5=e7c75dc2964ce80c19cb69140aae8614&key=TESTKEY123", link.Url);
   }

   [Fact]
   public async Task SearchAsync_Live_ShouldReturnBooksForDune() {
      var results = (await _plugin.SearchAsync("Dune", MediaType.Book, limit: 10)).ToList();

      Assert.NotEmpty(results);
      Assert.True(results.Count <= 10);

      var books = results.OfType<BookMedia>().ToList();
      Assert.Equal(results.Count, books.Count);
      Assert.All(books, b => {
         Assert.False(string.IsNullOrWhiteSpace(b.Title));
         Assert.False(string.IsNullOrWhiteSpace(b.SourceId));
         Assert.False(string.IsNullOrWhiteSpace(b.RawFormat));
         Assert.False(string.IsNullOrWhiteSpace(b.Size));
      });
   }

   [Fact]
   public async Task GetLatestsAsync_Live_ShouldReturnRecentBooks() {
      var results = (await _plugin.GetLatestsAsync(MediaType.Book)).ToList();

      Assert.NotEmpty(results);
      Assert.All(results.OfType<BookMedia>(), b => {
         Assert.False(string.IsNullOrWhiteSpace(b.Title));
         Assert.False(string.IsNullOrWhiteSpace(b.SourceId));
      });
   }

   [Fact]
   public async Task GetMediaDetailsAsync_Live_ShouldEnrichAndProvideDirectLink() {
      var searchResults = (await _plugin.SearchAsync("Dune", MediaType.Book, limit: 5)).OfType<BookMedia>().ToList();
      Assert.NotEmpty(searchResults);

      BookMedia candidate = searchResults[0];
      MediaBase detailed = await _plugin.GetMediaDetailsAsync(candidate);

      BookMedia detailedBook = Assert.IsType<BookMedia>(detailed);
      Assert.NotEmpty(detailedBook.Links);
      Assert.Contains(detailedBook.Links, l =>
         l.Protocol == LinkProtocol.Direct &&
         l.Url.Contains("get.php?md5=", StringComparison.OrdinalIgnoreCase) &&
         l.Url.Contains("key=", StringComparison.OrdinalIgnoreCase));
   }

   [Fact]
   public void FilterByAllowedLanguages_ShouldExcludeOtherLanguages() {
      List<BookMedia> books = [
         new BookMedia { SourceId = "1", Title = "A", Language = "French" },
         new BookMedia { SourceId = "2", Title = "B", Language = "German" },
         new BookMedia { SourceId = "3", Title = "C", Language = "English" },
         new BookMedia { SourceId = "4", Title = "D", Language = "English;French" },
         new BookMedia { SourceId = "5", Title = "E", Language = null }
      ];

      var frenchOnly = LibGen.FilterByAllowedLanguages(books, ["French"]);
      Assert.Equal(["1", "4"], frenchOnly.Select(b => b.SourceId).ToList());

      var frenchAndEnglish = LibGen.FilterByAllowedLanguages(books, ["French", "English"]);
      Assert.Equal(["1", "3", "4"], frenchAndEnglish.Select(b => b.SourceId).ToList());
   }

   [Fact]
   public async Task SearchAsync_Live_WithFrenchToggle_ShouldReturnOnlyFrenchBooks() {
      _plugin.Config.IncludeFrench = true;
      _plugin.Config.IncludeEnglish = false;

      var results = (await _plugin.SearchAsync("Dune", MediaType.Book, limit: 10)).OfType<BookMedia>().ToList();

      Assert.NotEmpty(results);
      Assert.All(results, b => Assert.Contains("French", b.Language ?? string.Empty, StringComparison.OrdinalIgnoreCase));
   }

   [Fact]
   public async Task SearchAsync_Live_WithFrenchAndEnglishToggles_ShouldReturnOnlyFrenchOrEnglishBooks() {
      _plugin.Config.IncludeFrench = true;
      _plugin.Config.IncludeEnglish = true;

      var results = (await _plugin.SearchAsync("Dune", MediaType.Book, limit: 10)).OfType<BookMedia>().ToList();

      Assert.NotEmpty(results);
      Assert.All(results, b => {
         string lang = b.Language ?? string.Empty;
         Assert.True(
            lang.Contains("French", StringComparison.OrdinalIgnoreCase) ||
            lang.Contains("English", StringComparison.OrdinalIgnoreCase),
            $"Unexpected language: '{lang}'");
      });
   }

   [Fact]
   public async Task GetLatestsAsync_Live_WithFrenchToggle_ShouldReturnOnlyFrenchBooks() {
      _plugin.Config.IncludeFrench = true;
      _plugin.Config.IncludeEnglish = false;

      var results = (await _plugin.GetLatestsAsync(MediaType.Book)).OfType<BookMedia>().ToList();

      Assert.NotEmpty(results);
      Assert.All(results, b => Assert.Contains("French", b.Language ?? string.Empty, StringComparison.OrdinalIgnoreCase));
   }
}
