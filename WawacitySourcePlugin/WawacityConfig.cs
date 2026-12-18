using System.ComponentModel.DataAnnotations;

namespace WawacitySourcePlugin;

public enum WawacityEbookCategory {
   [Display(Name = "Books (Livres)")]
   Livres,

   [Display(Name = "Comics (BD)")]
   Bd,

   [Display(Name = "Mangas")]
   Mangas,

   [Display(Name = "Magazines")]
   Magazines,

   [Display(Name = "Newspapers (Journaux)")]
   Journaux,

   [Display(Name = "Audiobooks")]
   Audiobooks
}

public class WawacityConfig {
   [Display(
      Name = "Base URL",
      Description = "Current Wawacity domain URL (once set properly, it updates automatically).",
      Prompt = "https://www.wawacity.xxx/")]
   public string BaseUrl { get; set; } = string.Empty;

   [Display(
      Name = "Ebook Category",
      Description = "Category used for ebook searches and latest releases. Leave unset to include all categories.",
      Prompt = "All categories")]
   public WawacityEbookCategory? EbookCategory { get; set; } = WawacityEbookCategory.Livres;
}
