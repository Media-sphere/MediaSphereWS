using MediaSphereCore.Helpers;
using Xunit;

namespace MediaSphereWSTests.Helpers;

public class ByteSizeHelperTests {
   [Theory]
   [InlineData(0, "0 o")]
   [InlineData(-50, "0 o")]
   [InlineData(512, "512 o")]
   [InlineData(1024, "1 Ko")]
   [InlineData(1536, "1.5 Ko")]
   [InlineData(1048576, "1 Mo")]
   [InlineData(1073741824, "1 Go")]
   [InlineData(1099511627776, "1 To")]
   public void Format_FromLong_ReturnsExpectedString(long bytes, string expected) {
      var result = ByteSizeHelper.Format(bytes);
      Assert.Equal(expected, result);
   }

   [Fact]
   public void Format_FromDouble_WorksCorrectly() {
      Assert.Equal("1.5 Go", ByteSizeHelper.Format(1.5 * 1024 * 1024 * 1024));
   }

   [Fact]
   public void Format_FromByteArray_ReturnsCorrectSize() {
      byte[] data = new byte[2048];
      Assert.Equal("2 Ko", ByteSizeHelper.Format(data));
      Assert.Equal("0 o", ByteSizeHelper.Format((byte[]?)null));
   }

   [Theory]
   [InlineData("550 Mo", 550L * 1024 * 1024)]
   [InlineData("1.5 Go", (long)(1.5 * 1024 * 1024 * 1024))]
   [InlineData("700 KB", 700L * 1024)]
   [InlineData("100 o", 100L)]
   [InlineData("1,2 Go", (long)(1.2 * 1024 * 1024 * 1024))]
   [InlineData("invalid", 0L)]
   [InlineData(null, 0L)]
   public void ParseToBytes_ReturnsExpectedBytes(string? input, long expected) {
      var result = ByteSizeHelper.ParseToBytes(input);
      Assert.Equal(expected, result);
   }

   [Fact]
   public void SumToBytes_FromStrings_SumsCorrectly() {
      var list = new[] { "512 Mo", "512 Mo", "1 Go" };
      long total = ByteSizeHelper.SumToBytes(list);
      Assert.Equal(2L * 1024 * 1024 * 1024, total);
   }

   [Fact]
   public void Format_FromListOfStrings_SumsAndFormats() {
      var list = new[] { "500 Mo", "524 Mo" };
      string formatted = ByteSizeHelper.Format(list);
      Assert.Equal("1 Go", formatted);
   }

   [Fact]
   public void SumToBytes_FromByteArrays_SumsCorrectly() {
      var list = new[] { new byte[1000], new byte[24] };
      long total = ByteSizeHelper.SumToBytes(list);
      Assert.Equal(1024L, total);
      Assert.Equal("1 Ko", ByteSizeHelper.Format(list));
   }

   [Fact]
   public void SumToBytes_FromLongs_SumsCorrectly() {
      var list = new long[] { 1024, 2048 };
      long total = ByteSizeHelper.SumToBytes(list);
      Assert.Equal(3072L, total);
      Assert.Equal("3 Ko", ByteSizeHelper.Format(list));
   }
}
