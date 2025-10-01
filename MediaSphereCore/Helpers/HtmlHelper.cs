using HtmlAgilityPack;

namespace MediaSphereCore.Helpers; 
public static class HtmlHelper {
   public static HtmlDocument LoadDocument(string html) {
      var doc = new HtmlDocument();
      doc.LoadHtml(html);
      return doc;
   }
}
