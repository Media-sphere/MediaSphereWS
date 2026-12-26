using System.Text.RegularExpressions;

namespace WawacitySourcePlugin;

internal static partial class WawacityRegex {
   [GeneratedRegex(@"(?:Saison|Season|S)\s*(\d{1,2})", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   public static partial Regex Season();

   [GeneratedRegex(@"(?:É|E)pisode\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   public static partial Regex Episode();

   [GeneratedRegex(@"^partie(\s*\d+|\b)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
   public static partial Regex PartLink();

   [GeneratedRegex(@"\s*\[[^\]]+\]\s*$", RegexOptions.Compiled)]
   public static partial Regex EbookCategorySuffix();

   [GeneratedRegex(@"\s*\((\d{4})\)\s*$", RegexOptions.Compiled)]
   public static partial Regex TrailingYear();
}
