using MediaSphereWS.Helpers;

namespace MediaSphereWS.Tests.Helpers;

public class StringSimilarityHelperTests {
   [Theory]
   [InlineData("L'Été de Kikujiro!", "l ete de kikujiro")]
   [InlineData("Solo-Leveling: Arise", "solo leveling arise")]
   [InlineData("   ", "")]
   public void NormalizeTitle_ShouldStripDiacriticsPunctuationAndCase(string input, string expected) {
      Assert.Equal(expected, StringSimilarityHelper.NormalizeTitle(input));
   }

   [Fact]
   public void CalculateLevenshteinSimilarity_ExactMatch_ShouldReturnOne() {
      Assert.Equal(1.0, StringSimilarityHelper.CalculateLevenshteinSimilarity("inception", "inception"));
   }

   [Fact]
   public void LevenshteinDistance_SingleEdit_ShouldReturnOne() {
      Assert.Equal(1, StringSimilarityHelper.LevenshteinDistance("kitten", "sitten"));
   }
}
