using MediaSphereCore.Enums;

namespace MediaSphereCore.Helpers;

public static class BookFormatHelper {
   public static BookFormat Parse(string? rawFormat) {
      if (string.IsNullOrWhiteSpace(rawFormat)) return BookFormat.Unknown;

      string normalized = rawFormat.Trim().TrimStart('.').ToLowerInvariant();
      return normalized switch {
         "epub" => BookFormat.EPUB,
         "pdf" => BookFormat.PDF,
         "mobi" or "prc" => BookFormat.MOBI,
         "azw3" or "azw" or "kf8" => BookFormat.AZW3,
         "cbz" => BookFormat.CBZ,
         "cbr" => BookFormat.CBR,
         "djvu" or "djv" => BookFormat.DJVU,
         "fb2" or "fb2.zip" => BookFormat.FB2,
         "txt" => BookFormat.TXT,
         "rtf" => BookFormat.RTF,
         "docx" or "doc" => BookFormat.DOCX,
         "chm" => BookFormat.CHM,
         _ => BookFormat.Unknown
      };
   }
}
