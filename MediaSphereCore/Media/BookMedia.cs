using MediaSphereCore.Enums;

namespace MediaSphereCore.Media;

public class BookMedia : MediaBase {
   public override MediaType Type => MediaType.Book;

   /// <summary>
   /// Auteur(s) du livre.
   /// </summary>
   public string? Author { get; set; }

   /// <summary>
   /// Maison d'édition.
   /// </summary>
   public string? Publisher { get; set; }

   /// <summary>
   /// Langue du livre (ex: "French", "English").
   /// </summary>
   public string? Language { get; set; }

   /// <summary>
   /// Format normalisé du fichier (EPUB, PDF, MOBI, AZW3, CBZ...).
   /// </summary>
   public BookFormat Format { get; set; } = BookFormat.Unknown;

   /// <summary>
   /// Extension / format brut tel que fourni par la source (utile si Format == Unknown).
   /// </summary>
   public string? RawFormat { get; set; }

   /// <summary>
   /// Numéro ISBN (10 ou 13).
   /// </summary>
   public string? Isbn { get; set; }

   /// <summary>
   /// Nombre de pages.
   /// </summary>
   public int? Pages { get; set; }

   /// <summary>
   /// Nom de la série / collection (ex: "Le cycle de Dune 1").
   /// </summary>
   public string? Series { get; set; }

   /// <summary>
   /// Édition (ex: "2nd ed.").
   /// </summary>
   public string? Edition { get; set; }
}
