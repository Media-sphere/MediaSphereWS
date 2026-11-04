using System.Globalization;
using System.Text.RegularExpressions;

namespace MediaSphereCore.Helpers;

/// <summary>
/// Helper utilitaire bidirectionnel pour le formatage et le parsing des tailles d'octets,
/// avec support des types primitifs (long, double, byte[]), des chaînes avec unités et des collections.
/// </summary>
public static partial class ByteSizeHelper {
   private static readonly string[] Units = ["o", "Ko", "Mo", "Go", "To", "Po"];

   [GeneratedRegex(@"([\d.]+)\s*([a-zA-Z]+)", RegexOptions.Compiled)]
   private static partial Regex SizePatternRegex();

   #region Format (Bytes -> String)

   /// <summary>
   /// Formate un nombre d'octets en chaîne lisible (ex: "550 Mo", "1.2 Go").
   /// </summary>
   public static string Format(long bytes) {
      if (bytes <= 0) return "0 o";
      double size = bytes;
      int unit = 0;
      while (size >= 1024 && unit < Units.Length - 1) {
         size /= 1024;
         unit++;
      }
      return $"{size.ToString("0.##", CultureInfo.InvariantCulture)} {Units[unit]}";
   }

   /// <summary>
   /// Formate un nombre d'octets (double) en chaîne lisible.
   /// </summary>
   public static string Format(double bytes) => Format((long)Math.Max(0, bytes));

   /// <summary>
   /// Formate la taille d'un tableau d'octets en chaîne lisible.
   /// </summary>
   public static string Format(byte[]? byteArray) {
      if (byteArray == null || byteArray.Length == 0) return "0 o";
      return Format(byteArray.LongLength);
   }

   /// <summary>
   /// Réduit une collection d'octets (long) et la formate en chaîne lisible.
   /// </summary>
   public static string Format(IEnumerable<long>? byteCounts) {
      if (byteCounts == null) return "0 o";
      long total = 0;
      foreach (var b in byteCounts) total += b;
      return Format(total);
   }

   /// <summary>
   /// Réduit une collection de tableaux d'octets (byte[]) et la formate en chaîne lisible.
   /// </summary>
   public static string Format(IEnumerable<byte[]?>? byteArrays) {
      if (byteArrays == null) return "0 o";
      long total = 0;
      foreach (var arr in byteArrays) {
         if (arr != null) total += arr.LongLength;
      }
      return Format(total);
   }

   /// <summary>
   /// Réduit une collection de chaînes avec unités (ex: ["500 Mo", "1.5 Go"]) directement en chaîne formatée.
   /// </summary>
   public static string Format(IEnumerable<string?>? sizeStrings) {
      long total = SumToBytes(sizeStrings);
      return total > 0 ? Format(total) : string.Empty;
   }

   #endregion

   #region Parse (String -> Bytes)

   /// <summary>
   /// Parse une chaîne de taille avec unité (ex: "550 Mo", "1.2 Go", "700 KB") en nombre total d'octets.
   /// </summary>
   public static long ParseToBytes(string? sizeStr) {
      return TryParseToBytes(sizeStr, out long bytes) ? bytes : 0;
   }

   /// <summary>
   /// Tente de parser une chaîne de taille avec unité en nombre d'octets.
   /// </summary>
   public static bool TryParseToBytes(string? sizeStr, out long bytes) {
      bytes = 0;
      if (string.IsNullOrWhiteSpace(sizeStr)) return false;

      var match = SizePatternRegex().Match(sizeStr.Replace(',', '.'));
      if (!match.Success) return false;
      if (!double.TryParse(match.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double value)) return false;
      string unit = match.Groups[2].Value.ToUpperInvariant();

      bytes = unit switch {
         "PO" or "PB" or "PIB" => (long)(value * 1024L * 1024L * 1024L * 1024L * 1024L),
         "TO" or "TB" or "TIB" => (long)(value * 1024L * 1024L * 1024L * 1024L),
         "GO" or "GB" or "GIB" => (long)(value * 1024L * 1024L * 1024L),
         "MO" or "MB" or "MIB" => (long)(value * 1024L * 1024L),
         "KO" or "KB" or "KIB" => (long)(value * 1024L),
         "O" or "B" or "OCTETS" or "BYTES" => (long)value,
         _ => 0
      };

      return bytes > 0;
   }

   #endregion

   #region Reduce / Collections (Sum -> Bytes)

   /// <summary>
   /// Calcule la somme en octets d'une collection de chaînes de tailles (ex: ["500 Mo", "1.5 Go"]).
   /// </summary>
   public static long SumToBytes(IEnumerable<string?>? sizeStrings) {
      if (sizeStrings == null) return 0;
      long total = 0;
      foreach (var s in sizeStrings) {
         total += ParseToBytes(s);
      }
      return total;
   }

   /// <summary>
   /// Calcule la somme totale d'octets d'une collection de tableaux d'octets (byte[]).
   /// </summary>
   public static long SumToBytes(IEnumerable<byte[]?>? byteArrays) {
      if (byteArrays == null) return 0;
      long total = 0;
      foreach (var arr in byteArrays) {
         if (arr != null) total += arr.LongLength;
      }
      return total;
   }

   /// <summary>
   /// Calcule la somme totale d'octets d'une collection de nombres d'octets.
   /// </summary>
   public static long SumToBytes(IEnumerable<long>? byteCounts) {
      if (byteCounts == null) return 0;
      long total = 0;
      foreach (var count in byteCounts) total += count;
      return total;
   }

   #endregion
}
