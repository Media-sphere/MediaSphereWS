using System.ComponentModel.DataAnnotations;

namespace LibGenSourcePlugin;

public class LibGenConfig {
   [Display(
      Name = "Base URL",
      Description = "Library Genesis mirror URL.",
      Prompt = "https://libgen.li/")]
   public string BaseUrl { get; set; } = "https://libgen.li/";

   [Display(
      Name = "French",
      Description = "Include books in French. Leave all languages unchecked to search all languages.",
      GroupName = "Languages")]
   public bool IncludeFrench { get; set; } = true;

   [Display(
      Name = "English",
      Description = "Include books in English. Leave all languages unchecked to search all languages.",
      GroupName = "Languages")]
   public bool IncludeEnglish { get; set; } = false;

   [Display(
      Name = "Books (Non-Fiction)",
      Description = "General books, textbooks, science, IT, and essays.",
      GroupName = "Categories")]
   public bool IncludeNonFiction { get; set; } = false;

   [Display(
      Name = "Fiction",
      Description = "Novels, sci-fi, fantasy, thrillers, and literature.",
      GroupName = "Categories")]
   public bool IncludeFiction { get; set; } = true;

   [Display(
      Name = "Comics & Manga",
      Description = "Comics, graphic novels, and manga.",
      GroupName = "Categories")]
   public bool IncludeComics { get; set; } = false;

   [Display(
      Name = "Magazines",
      Description = "Periodicals and magazines.",
      GroupName = "Categories")]
   public bool IncludeMagazines { get; set; } = false;

   [Display(
      Name = "Scientific Articles",
      Description = "Academic papers and scientific articles (SciMag).",
      GroupName = "Categories")]
   public bool IncludeArticles { get; set; } = false;

   [Display(
      Name = "Standards",
      Description = "Technical standards and specifications.",
      GroupName = "Categories")]
   public bool IncludeStandards { get; set; } = false;
}
